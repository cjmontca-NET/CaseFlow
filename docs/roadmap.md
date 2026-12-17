# Roadmap

Each item is a self-contained PR, so the commit history tells the story.

- [x] **Transactional outbox** for `case-submitted` (Dapr state transactions with outbox, [ADR 0009](adr/0009-transactional-outbox.md)).
- [x] **Multi-agent workflow** (Agent Framework Workflows): screen → classify → extract → second reviewer → decide ([ADR 0007](adr/0007-multi-agent-triage-workflow.md)).
- [x] **MCP server** in .NET exposing the procedure catalogue so any agent/IDE can use it ([ADR 0008](adr/0008-procedures-mcp-server.md)).
- [x] **Evaluation suite** with `Microsoft.Extensions.AI.Evaluation` over a dataset of real-looking requests.
- [x] **AuthN/AuthZ**: OpenID Connect with Keycloak locally (Entra ID planned in Azure); roles citizen and civil servant ([ADR 0010](adr/0010-authentication-and-authorisation.md)).
- [x] **Audit trail**: domain events consumed by a central Azure Function (isolated worker) with an append-only log ([ADR 0011](adr/0011-audit-trail-azure-function.md)).
- [x] **React + TypeScript front-end** (Redux Toolkit, Vitest): citizen form + review inbox.
- [x] **Integration tests** with `Aspire.Hosting.Testing`, real Dapr and Redis, and a scripted model.
- [ ] **Deploy** to Azure Container Apps with `azd`: not carried out, because of its running cost. Design, estimate and open questions in [deployment.md](deployment.md).
