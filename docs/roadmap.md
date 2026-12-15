# Roadmap

Each item is a self-contained PR, so the commit history tells the story.

- [ ] **Transactional outbox** for `case-submitted` (Dapr state transactions with outbox).
- [ ] **Multi-agent workflow** (Agent Framework Workflows): classifier → document extractor → reviewer agent.
- [ ] **MCP server** in .NET exposing the procedure catalogue so any agent/IDE can use it.
- [x] **Evaluation suite** with `Microsoft.Extensions.AI.Evaluation` over a dataset of real-looking requests.
- [ ] **AuthN/AuthZ**: OAuth2/OIDC with Keycloak locally / Entra ID in Azure; roles citizen vs civil servant.
- [ ] **Audit trail**: publish domain events to a centralised audit function (Azure Functions isolated).
- [x] **React + TypeScript front-end** (Redux Toolkit, Vitest): citizen form + review inbox.
- [x] **Integration tests** with `Aspire.Hosting.Testing`, real Dapr and Redis, and a scripted model.
- [ ] **Deploy** to Azure Container Apps with `azd` (Service Bus + Cosmos DB components).
