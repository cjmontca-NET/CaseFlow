# AGENTS.md — context for AI coding assistants

This file gives an AI assistant (Claude Code, GitHub Copilot, Cursor…) the context it needs to work on this repo.
Copy it as `CLAUDE.md` for Claude Code or `.github/copilot-instructions.md` for Copilot if your tool doesn't read `AGENTS.md`.

## Purpose of the project

CaseFlow is a **portfolio project** by a Senior .NET full-stack developer. It shows, with original code and a
fictional domain, the kind of system he built professionally: automating public-administration processes with AI
on top of .NET microservices, Dapr, Azure messaging and Cosmos DB.

- The audience is **recruiters and technical interviewers**. Code must be clean, idiomatic, and easy to explain in a 30-minute walkthrough.
- **Never** reference real clients, former employers, internal project names or real systems. The domain is a generic Spanish public administration.
- Code, comments, commits and docs are in **English**. Citizen requests in sample data may be in Spanish; the agent's `Summary` is always in English.

## Domain

Citizens submit requests (`Case`). An AI agent classifies each one into an administrative procedure from a catalogue.
A civil servant reviews it when the AI is not confident (**human-in-the-loop**).

Business rule (lives in the domain, `Case.ApplyAutomaticTriage`): an AI triage is accepted automatically only if
`confidence >= Triage:AutoAcceptThreshold` (default 0.8) **and** no required information is missing. Otherwise the case goes to `PendingHumanReview`.

Statuses: `Submitted → Triaged | PendingHumanReview → Triaged → Closed`.

## Architecture

```
Citizen → Cases API ──(case-submitted)──► Dapr pub/sub ──► Triage API (AI agent + tools)
             ▲  │                                              │
             │  └── Dapr state store (Redis / Cosmos DB)       │
             └──────────────(case-triaged)─────────────────────┘
```

| Project | Responsibility |
|---|---|
| `src/CaseFlow.AppHost` | .NET Aspire orchestration: services, Dapr sidecars, Ollama + Open WebUI |
| `src/CaseFlow.ServiceDefaults` | OpenTelemetry (including `Microsoft.Extensions.AI` / Agent Framework sources), health checks, resilience, service discovery |
| `src/BuildingBlocks/CaseFlow.Contracts` | Integration events + topic names (public contract between services) |
| `src/Services/Cases/*.Domain` | `Case` aggregate, `TriageDecision` value object, domain events, `DomainException` |
| `src/Services/Cases/*.Application` | `CaseService` use cases; port `ICaseRepository` (saving a new case also publishes its event, ADR 0009); `TriageOptions` |
| `src/Services/Cases/*.Infrastructure` | Dapr adapters (`DaprCaseRepository`, with the outbox transaction) |
| `src/Services/Cases/*.Api` | Minimal APIs, ProblemDetails (`DomainExceptionHandler` → 422), Dapr subscription `/events/case-triaged` |
| `src/BuildingBlocks/CaseFlow.Procedures` | Procedure catalogue data (`ProcedureCatalog`), shared by the MCP server and Triage |
| `src/Services/Procedures/CaseFlow.Procedures.Mcp` | MCP server (streamable HTTP, stateless) with the catalogue tools (ADR 0008) |
| `src/Services/Audit/CaseFlow.Audit.Functions` | Azure Function (isolated): consumes the events through Dapr, append-only audit log in Table Storage (ADR 0011) |
| `src/Services/Triage/CaseFlow.Triage.Api` | `TriageAgent` (owns the agents) + `TriageWorkflow` (Agent Framework Workflows executors, ADR 0007), `ProcedureCatalog` tools, guardrails, `/events/case-submitted`, `/api/triage/preview` |
| `src/Web/caseflow-web` | React + TypeScript front end (Vite, RTK Query, Vitest): citizen form + review inbox (ADR 0006) |
| `evals/CaseFlow.Triage.Evaluation` | On-demand evaluation of the real agent over a labelled dataset (not part of CI tests) |
| `tests/*` | xUnit v3: unit tests (domain + agent with a fake `IChatClient`) and integration tests (ADR 0005) |

Dependency rule: Domain ← Application ← Infrastructure ← Api. The Domain has no external dependencies.

## Tech stack and versions (keep them aligned)

- **.NET 10 (LTS)**, C# latest, `global.json` pins SDK 10.0.100 with `rollForward: latestFeature`.
- **Central Package Management**: all versions live in `Directory.Packages.props`; csproj files have `PackageReference` without versions.
- **Aspire 17**: AppHost uses `Microsoft.NET.Sdk` + `Aspire.Hosting.AppHost` + `Aspire.Hosting.Dotnet`, and services are added with `builder.AddDotnetProject("name", "relative/path")`. Do **not** go back to `Aspire.AppHost.Sdk` / `AddProject<Projects.X>()` (obsolete, warning ASPIRE012).
- **Dapr**: `CommunityToolkit.Aspire.Hosting.Dapr` 13.0.0 (latest stable; works with Aspire 17). Components in `dapr/components` (pubsub + statestore on the Redis created by `dapr init`). The state store is scoped to `cases-api`.
- **AI**: `Microsoft.Agents.AI` 1.x on `Microsoft.Extensions.AI.IChatClient`. Ollama through `CommunityToolkit.Aspire.Hosting.Ollama` / `CommunityToolkit.Aspire.OllamaSharp` (connection name `chat-model`). Default model `qwen2.5:3b`, overridable with `--Ollama:Model=...`. Models must support tool calling.
- **Tests**: xUnit v3 on **Microsoft Testing Platform**, enabled in `global.json` (`"test": { "runner": "Microsoft.Testing.Platform" }`). The VSTest runner fails on the .NET 10 SDK. Test projects have `OutputType=Exe` and a global `using Xunit`.
- **Build**: `TreatWarningsAsErrors=true` and `AnalysisLevel=latest-recommended` in `Directory.Build.props`. A curated `NoWarn` list there silences noisy analyzers and the experimental AI diagnostics. Add to it only with a reason.

## Conventions

- Minimal APIs grouped per feature (`MapCaseEndpoints`); return `TypedResults`/`Results`; errors as RFC 9457 ProblemDetails.
- Logging uses `[LoggerMessage]` source generators (classes are `partial`).
- Time comes from an injected `TimeProvider` (tests use a fixed clock). IDs are `Guid.CreateVersion7`.
- Aggregates expose behaviour, not setters. Persistence goes through `CaseSnapshot` (`ToSnapshot` / `Rehydrate`). Snapshots must survive `JsonSerializerOptions.Web` (Dapr's serializer); there is a test for it.
- The agent gets the catalogue through `IProcedureToolSource`: MCP in the service, `LocalProcedureTools` in tests and evals. Keep `ProcedureCatalog.Find` for guardrails.
- A `Workflow` cannot be reused across runs: build one per case (`TriageAgent.TriageAsync`). Agents may only propose; `DecideExecutor` and the domain rule decide.
- Every API endpoint states who may call it; event endpoints use `RequireDaprApiToken()` (ADR 0010). Never take the user's identity from the request body.
- Integration event handlers must be **idempotent** (Dapr delivers at least once).
- AI code rules:
  - The agent must only use procedure codes returned by its tools.
  - Never combine tools and a response format in one call. Missing information is decided in code from verified quotes.
  - Model output is always typed (`RunAsync<T>`) and passed through `TriageAgent.Sanitize` before use.
  - The citizen's text is screened by `InjectionGuard`, wrapped in delimiters and treated as data (ADR 0004). Never tune the guard on the held-out attacks.
  - Unit tests never call a real LLM; use a fake `IChatClient`. Model quality belongs in an evaluation suite.
- Every architectural decision gets a short ADR in `docs/adr` (context / decision / consequences).

## How to run

Prerequisites: .NET 10 SDK, Node.js 24, Docker, Dapr CLI with `dapr init` run (without sudo), Azure Functions Core Tools v4 (`func` on the PATH).

```bash
dotnet run --project src/CaseFlow.AppHost   # Aspire dashboard URL is printed in the console
dotnet build                                # must stay at 0 warnings
dotnet test                                 # 68 tests, all green (integration ones need dapr init)
npm test --prefix src/Web/caseflow-web      # 4 front-end tests (after npm ci)
```

On first run, the Ollama image and model download take several minutes; `triage-api` waits for the model.
Cases API Scalar UI: `http://localhost:<port>/scalar` (port shown in the dashboard). Sample calls are in `requests.http`.

## Current status

- ✅ Skeleton done: domain, use cases, Dapr adapters, Cases + Triage APIs, agent with tools + structured output + guardrails, Aspire host, OpenTelemetry, CI (GitHub Actions), README, architecture doc, ADR 0001 (Dapr) and ADR 0002 (Agent Framework + HITL), ADR 0003 (multi-step triage), ADR 0004 (prompt-injection defence), ADR 0005 (integration tests), ADR 0006 (front end), ADR 0007 (multi-agent workflow), ADR 0008 (procedures MCP server), ADR 0009 (transactional outbox), ADR 0010 (authentication), ADR 0011 (audit function), roadmap.
- ✅ React front end (citizen form + review inbox), verified in a browser against the running app.
- ✅ Builds with 0 warnings; 68 .NET tests (46 unit, 22 integration) and 4 front-end tests pass.
- ✅ End-to-end run with Dapr + Ollama (`qwen2.5:3b`, CPU, about 1 to 2 min per case): 4/4 sample requests got the right procedure, 3/4 the right missing information.
- ⚠️ Evaluation (22 cases, `qwen2.5:3b`, with the workflow): procedure 21/22, missing information 18/22, injection flag 20/22, no unsafe acceptance 22/22. Single cases vary between runs (small model on CPU); see docs/evaluation.md.
- ⏸️ Not deployed to Azure, by decision (cost); see `docs/deployment.md`.
- ✅ Summaries are one English sentence, written from the request alone, without identity numbers or emails.

## Next steps (suggested order, one PR each)

1. **Verify end-to-end** and fix anything found (ports in `requests.http`, model behaviour with tool calling).
2. **GPU for Ollama** (optional): `.WithGPUSupport()` on the Ollama resource; requires `nvidia-container-toolkit`.
3. ~~**Multi-agent workflow**~~ done (`TriageWorkflow`, ADR 0007): screen → classify → extract → second reviewer → decide.
4. ~~**MCP server**~~ done (`CaseFlow.Procedures.Mcp`, ADR 0008): the Triage agent reads the catalogue through MCP; usable from an IDE with `.mcp.json`. Case lookup is not exposed until there is authorisation.
5. ~~**Evaluation suite**~~ done (`evals/`). Still to improve: held-out prompt-injection attacks (ADR 0004).
6. ~~**Transactional outbox**~~ done (Dapr state store outbox, ADR 0009).
7. ~~**AuthN/AuthZ**~~ done (OIDC, Keycloak in Aspire, ADR 0010). Entra ID is for the deployment step.
8. ~~**Audit trail**~~ done (`CaseFlow.Audit.Functions`, ADR 0011).
9. ~~**React + TypeScript front-end**~~ done (`src/Web/caseflow-web`).
10. ~~**Integration tests**~~ done (`tests/CaseFlow.IntegrationTests`).
11. **Deploy** to Azure Container Apps with `azd`: on hold because of its running cost (design in `docs/deployment.md`). Do not create Azure resources unless asked.

When finishing a step: keep the build at 0 warnings, add or update tests, update `README.md`, `docs/roadmap.md` and this file's "Current status".
