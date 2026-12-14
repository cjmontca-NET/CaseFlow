# CaseFlow — AI-assisted case triage for public administrations

Event-driven .NET 10 microservices where an **AI agent** classifies citizen requests into administrative
procedures, and a **civil servant stays in the loop** whenever the AI is not confident.

![.NET 10](https://img.shields.io/badge/.NET-10_LTS-512BD4) ![Aspire](https://img.shields.io/badge/.NET_Aspire-orchestration-512BD4) ![Dapr](https://img.shields.io/badge/Dapr-pub%2Fsub%20%2B%20state-0D2192) ![Agent Framework](https://img.shields.io/badge/Microsoft_Agent_Framework-1.x-0078D4)

## Why this project
It reproduces, with my own code and a fictional domain, the kind of system I have built professionally:
automating public-sector processes with AI on top of .NET microservices, Dapr, Azure messaging and Cosmos DB.

## See it working

A citizen writes in Spanish:

```http
POST /api/cases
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
  "status": 2,
  "triage": {
    "procedureCode": "PADRON-ALTA",
    "priority": 1,
    "summary": "The citizen requests to be enrolled in the municipal census on Real 10 street, San Fernando.",
    "confidence": 0.99,
    "missingInformation": ["identity document"]
  },
  "history": [
    { "status": 0, "reason": "Submitted by applicant" },
    { "status": 2, "reason": "Sent to human review (confidence 99 %, missing info: 1)" }
  ]
}
```

The model is very confident, but the citizen did not provide an identity document, so the domain rule sends the case to a civil servant (`status: 2` is `PendingHumanReview`).

### One trace across services, broker, agent and model

![Distributed trace of a case: Cases API, Dapr pub/sub, agent tool calls and LLM calls](docs/images/aspire-trace.png)

### Orchestrated with .NET Aspire

![Aspire dashboard with both APIs, their Dapr sidecars, Ollama and Open WebUI](docs/images/aspire-resources.png)

## What it shows

| Area | Implementation |
|---|---|
| **AI agents** | Microsoft Agent Framework agent with **function calling** (tools), **structured output**, guardrails against hallucinated codes and prompt-injection mitigation |
| **Human-in-the-loop** | Business rule in the domain: auto-accept only above a confidence threshold and with no missing information |
| **Architecture** | Clean Architecture + DDD aggregate, ports & adapters, integration events, idempotent consumers |
| **Cloud-native** | .NET Aspire orchestration, Dapr sidecars (pub/sub + state), infrastructure swappable by YAML |
| **Observability** | OpenTelemetry traces/metrics/logs, including LLM calls, in the Aspire dashboard |
| **Quality** | xUnit v3 on Microsoft Testing Platform, LLM replaced by a fake `IChatClient` in tests, warnings as errors, CI on GitHub Actions |
| **API** | Minimal APIs, OpenAPI + Scalar UI, RFC 9457 ProblemDetails |

See [docs/architecture.md](docs/architecture.md) and the [ADRs](docs/adr).

## Run it locally

**Prerequisites:** .NET 10 SDK · Docker (or Podman) · [Dapr CLI](https://docs.dapr.io/getting-started/install-dapr-cli/) initialised with `dapr init`

```bash
dotnet run --project src/CaseFlow.AppHost
```

The Aspire dashboard opens with every service, its Dapr sidecar and an Ollama container.
The first run downloads the model (`qwen2.5:3b` by default, ~1.9 GB). On CPU, expect a couple of minutes per triage. To use another model that supports tool calling:

```bash
dotnet run --project src/CaseFlow.AppHost -- --Ollama:Model=llama3.2
```

Then use [`requests.http`](requests.http) or the Scalar UI at `/scalar` of each service.
`POST /api/triage/preview` on the Triage API runs the agent synchronously, which is handy for trying prompts.

## Tests

```bash
dotnet test
```

## AI evaluation

Unit tests use a fake model, so they say nothing about how good the answers are. An on-demand suite built on
`Microsoft.Extensions.AI.Evaluation` runs the real agent against [15 labelled requests](evals/CaseFlow.Triage.Evaluation/dataset.json)
and scores the procedure, the missing information and whether any case was accepted that a person should have reviewed.
Latest results ([docs/evaluation.md](docs/evaluation.md), one run with `qwen2.5:3b`): right procedure in 14/15, exact missing
information in 11/15, and no case accepted that needed a person. The one wrong procedure is the prompt-injection case: the
small model followed the instruction hidden in the request, and only the human-in-the-loop rule stopped it from being accepted.

It needs an Ollama server with the model pulled:

```bash
docker run -d --name ollama-eval -p 11434:11434 -v ollama-eval:/root/.ollama ollama/ollama
docker exec ollama-eval ollama pull qwen2.5:3b
dotnet run --project evals/CaseFlow.Triage.Evaluation -- http://localhost:11434 qwen2.5:3b docs/evaluation.md
```

## Roadmap
Multi-agent workflow, MCP server, OAuth2/OIDC, React front-end, Azure Container Apps deployment.
Details in [docs/roadmap.md](docs/roadmap.md).

## License
MIT
