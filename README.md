# CaseFlow — AI-assisted case triage for public administrations

Event-driven .NET 10 microservices where an **AI agent** classifies citizen requests into administrative
procedures, and a **civil servant stays in the loop** whenever the AI is not confident.

![.NET 10](https://img.shields.io/badge/.NET-10_LTS-512BD4) ![Aspire](https://img.shields.io/badge/.NET_Aspire-orchestration-512BD4) ![Dapr](https://img.shields.io/badge/Dapr-pub%2Fsub%20%2B%20state-0D2192) ![Agent Framework](https://img.shields.io/badge/Microsoft_Agent_Framework-1.x-0078D4)

## Why this project
It reproduces, with my own code and a fictional domain, the kind of system I have built professionally:
automating public-sector processes with AI on top of .NET microservices, Dapr, Azure messaging and Cosmos DB.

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

## Roadmap
Multi-agent workflow, MCP server, AI evaluation suite, OAuth2/OIDC, React front-end, Azure Container Apps deployment.
Details in [docs/roadmap.md](docs/roadmap.md).

## License
MIT
