# Architecture

```mermaid
flowchart LR
    citizen([Citizen<br/>React front end]) -->|POST /api/cases| cases[Cases API<br/>Clean Architecture]
    cases -->|state| state[(Dapr state store<br/>Redis · Cosmos DB)]
    cases -- case-submitted --> bus{{Dapr pub/sub<br/>Redis · Azure Service Bus}}
    bus --> triage[Triage API<br/>Microsoft Agent Framework]
    triage -->|MCP tools| catalog[Procedures MCP server<br/>procedure catalogue]
    ide([IDE / other agents]) -.->|MCP| catalog
    triage -->|IChatClient| llm[(LLM<br/>Ollama · Azure OpenAI)]
    triage -- case-triaged --> bus
    bus --> cases
    bus --> audit[Audit Azure Function<br/>append-only log]
    reviewer([Civil servant<br/>review inbox]) -->|GET /api/cases · POST /review| cases
    aspire[.NET Aspire AppHost<br/>dashboard + OpenTelemetry] -.orchestrates.-> cases & triage & llm
```

The Azure services in the diagram are the intended targets; only the local ones have been run ([deployment.md](deployment.md)).

## Flow

1. A signed-in citizen submits a request ([ADR 0010](adr/0010-authentication-and-authorisation.md)). `Cases API` validates it in the domain (`Case.Submit`), and stores it through the Dapr state store, whose transactional outbox publishes `CaseSubmittedIntegrationEvent` in the same unit ([ADR 0009](adr/0009-transactional-outbox.md)).
2. `Triage API` receives the event and runs the **TriageAgent**, a multi-agent workflow ([ADR 0007](adr/0007-multi-agent-triage-workflow.md)) whose first step removes text that tries to steer it ([ADR 0004](adr/0004-prompt-injection-defence.md)): the LLM calls `ListProcedures` / `GetProcedureRequirements` (function calling), then tool-less calls return a typed classification, summarise the request in English and quote the evidence for each requirement; code decides what is missing ([ADR 0003](adr/0003-two-step-triage.md)). A second reviewer agent then checks the choice, and if it disagrees the confidence drops to 0 so a person decides.
3. Guardrails in `TriageAgent.Sanitize` reject hallucinated procedure codes, clamp confidence and normalise priority.
4. `Cases API` consumes `CaseTriagedIntegrationEvent` **idempotently**. The domain decides: accepted automatically only if confidence ≥ threshold **and** no information is missing; otherwise `PendingHumanReview`.
5. A civil servant completes the review (`/review`) → `Triaged`.

## Projects

| Project | Responsibility |
|---|---|
| `CaseFlow.AppHost` | .NET Aspire orchestration: services, Dapr sidecars, Ollama |
| `CaseFlow.ServiceDefaults` | OpenTelemetry (incl. AI traces), health checks, resilience |
| `CaseFlow.Contracts` | Integration events shared between services |
| `Cases.Domain` | Aggregate `Case`, value object `TriageDecision`, business rules |
| `Cases.Application` | Use cases (`CaseService`), port `ICaseRepository` (a new case and its event are saved together) |
| `Cases.Infrastructure` | Dapr adapters for state and pub/sub |
| `Cases.Api` | Minimal APIs, ProblemDetails, Dapr subscriptions |
| `Triage.Api` | AI agent, tools, guardrails, procedure catalogue |
| `Services/Procedures` (MCP) | MCP server with the procedure catalogue; the agent and any IDE read it through MCP ([ADR 0008](adr/0008-procedures-mcp-server.md)) |
| `Services/Audit` (Azure Function) | Append-only audit trail of submissions, AI triage and human reviews ([ADR 0011](adr/0011-audit-trail-azure-function.md)) |
| `Web/caseflow-web` | React front end: citizen form and review inbox ([ADR 0006](adr/0006-react-front-end-and-case-index.md)) |
