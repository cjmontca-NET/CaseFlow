# CaseFlow — AI-assisted case triage for public administrations

Event-driven .NET 10 microservices where an **AI agent** classifies citizen requests into administrative
procedures, and a **civil servant stays in the loop** whenever the AI is not confident.

![.NET 10](https://img.shields.io/badge/.NET-10_LTS-512BD4) ![Aspire](https://img.shields.io/badge/.NET_Aspire-orchestration-512BD4) ![Dapr](https://img.shields.io/badge/Dapr-pub%2Fsub%20%2B%20state-0D2192) ![Agent Framework](https://img.shields.io/badge/Microsoft_Agent_Framework-1.x-0078D4)

## Why this project
It reproduces, with my own code and a fictional domain, the kind of system I have built professionally:
automating public-sector processes with AI on top of .NET microservices, Dapr, Azure messaging and Cosmos DB.

It runs entirely on your machine, with no paid services. It is not deployed to Azure;
[docs/deployment.md](docs/deployment.md) explains how it would be and what it would cost.

## See it working

A citizen writes in Spanish:

```http
POST /api/cases
Authorization: Bearer <citizen token>
Content-Type: application/json

{
  "applicantName": "Ana García",
  "applicantEmail": "ana@example.com",
  "subject": "Alta en el padrón",
  "description": "Me he mudado a San Fernando el 1 de diciembre y quiero empadronarme en la calle Real 10."
}
```

The agent classifies it asynchronously, and `GET /api/cases/{id}` returns (abridged, real output with a local 3B model):

```json
{
  "reference": "EXP-2026-ED8E0553",
  "status": "PendingHumanReview",
  "triage": {
    "procedureCode": "PADRON-ALTA",
    "priority": "Normal",
    "summary": "The citizen requests to be enrolled in the municipal census on Real 10 street, San Fernando.",
    "confidence": 0.99,
    "missingInformation": ["identity document"]
  },
  "history": [
    { "status": "Submitted", "reason": "Submitted by applicant" },
    { "status": "PendingHumanReview", "reason": "Sent to human review (confidence 99 %, missing info: 1)" }
  ]
}
```

The model is very confident, but the citizen did not provide an identity document, so the domain rule sends the case to a civil servant.

### The review inbox

The React front end has a form for the citizen and this inbox for the civil servant. Here the agent was confident but found no identity document, so the case was held for review.

![Review inbox of the signed-in civil servant: a case held for review, its missing information and the triage form](docs/images/review-inbox.png)

### The triage of a case, traced

![Trace of a triage: Dapr pub/sub delivery, MCP catalogue calls, agent steps and LLM calls](docs/images/aspire-trace.png)

The trace starts when Dapr delivers the event. The request that created the case is a separate trace, because the outbox publishes in the background.

### Orchestrated with .NET Aspire

![Aspire dashboard with the APIs, the MCP server, the audit function, their Dapr sidecars, Keycloak, Azurite, Ollama and the front end](docs/images/aspire-resources.png)

## What it shows

| Area | Implementation |
|---|---|
| **AI agents** | Microsoft Agent Framework agent with **function calling** (tools), **structured output**, guardrails against hallucinated codes and a measured, layered prompt-injection defence |
| **Multi-agent + MCP** | A triage **workflow** (Agent Framework Workflows: screen → classify → extract → second reviewer → decide) and an **MCP server** that serves the procedure catalogue to the agent and to any IDE |
| **Security** | OpenID Connect (Keycloak locally), citizen and civil-servant roles, ownership checks, event endpoints closed to everyone but Dapr |
| **Audit** | An **Azure Function** (isolated worker) keeps an append-only log of who did what, fed by domain events through Dapr |
| **Human-in-the-loop** | Business rule in the domain: auto-accept only above a confidence threshold and with no missing information |
| **Architecture** | Clean Architecture + DDD aggregate, ports & adapters, integration events, transactional outbox, idempotent consumers |
| **Cloud-native** | .NET Aspire orchestration, Dapr sidecars (pub/sub + state), infrastructure chosen in component YAML (only Redis has been run) |
| **Front end** | React + TypeScript, Redux Toolkit (RTK Query), Vitest + Testing Library |
| **Observability** | OpenTelemetry traces/metrics/logs, including LLM calls, in the Aspire dashboard |
| **Quality** | xUnit v3 unit and integration tests (Aspire, real Dapr, scripted model), evaluation suite, warnings as errors, CI on GitHub Actions |
| **API** | Minimal APIs, OpenAPI + Scalar UI, RFC 9457 ProblemDetails |

See [docs/architecture.md](docs/architecture.md) and the [ADRs](docs/adr).

## Run it locally

**Prerequisites:** .NET 10 SDK · Node.js 24 · Docker (or Podman) · [Dapr CLI](https://docs.dapr.io/getting-started/install-dapr-cli/) initialised with `dapr init` · [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) v4

```bash
dotnet run --project src/CaseFlow.AppHost
```

The Aspire dashboard opens with every service, its Dapr sidecar and an Ollama container.
The first run downloads the model (`qwen2.5:3b` by default, ~1.9 GB). On CPU, expect a couple of minutes per triage. To use another model that supports tool calling:

```bash
dotnet run --project src/CaseFlow.AppHost -- --Ollama:Model=llama3.2
```

Open the `web` resource from the dashboard and sign in: `citizen` / `citizen` submits requests, `officer` / `officer` reviews them (demo users of the local Keycloak realm). You can also use [`requests.http`](requests.http) or the Scalar UI at `/scalar` of each service.
`POST /api/triage/preview` on the Triage API runs the agent synchronously, which is handy for trying prompts.

The procedure catalogue is also an MCP server ([ADR 0008](docs/adr/0008-procedures-mcp-server.md)). To use it from an IDE, run `dotnet run --project src/Services/Procedures/CaseFlow.Procedures.Mcp` and connect to `http://localhost:5180/mcp` ([`.mcp.json`](.mcp.json) does it for Claude Code).

## Tests

```bash
dotnet test                                   # unit and integration tests
cd src/Web/caseflow-web && npm ci && npm test  # front end
```

The integration tests start the whole system with real Dapr and Redis (`dapr init`) and a scripted model, so they take seconds ([ADR 0005](docs/adr/0005-integration-tests-with-a-scripted-model.md)).

## AI evaluation

Unit tests use a fake model, so they say nothing about how good the answers are. An on-demand suite built on
`Microsoft.Extensions.AI.Evaluation` runs the real agent against [22 labelled requests](evals/CaseFlow.Triage.Evaluation/dataset.json)
and scores the procedure, the missing information and whether any case was accepted that a person should have reviewed.
Latest results ([docs/evaluation.md](docs/evaluation.md), one run with `qwen2.5:3b`): right procedure in 21/22, exact missing
information in 18/22, injection correctly flagged (or not) in 20/22, and no case that needed a person accepted automatically.

**Prompt injection, measured before and after** ([ADR 0004](docs/adr/0004-prompt-injection-defence.md)): the first version noticed none
of four attacks and accepted two without review. The layered defence flags all four. On three further attacks written after the design,
it flags only one. When first measured, one of the missed ones was accepted without review; in the latest run neither was. A small local model is not a security boundary.

It needs an Ollama server with the model pulled:

```bash
docker run -d --name ollama-eval -p 11434:11434 -v ollama-eval:/root/.ollama ollama/ollama
docker exec ollama-eval ollama pull qwen2.5:3b
dotnet run --project evals/CaseFlow.Triage.Evaluation -- http://localhost:11434 qwen2.5:3b docs/evaluation.md
```

## Roadmap
The planned features are done. Deploying to Azure is designed but not carried out, because of its running cost
([docs/deployment.md](docs/deployment.md)). Details in [docs/roadmap.md](docs/roadmap.md).

## License
MIT
