# Azure deployment (designed, not deployed)

CaseFlow runs locally with `dotnet run --project src/CaseFlow.AppHost`. **It has not been deployed to Azure**: keeping a
public demo of a portfolio project online was not worth the monthly cost. This page records how it would be deployed,
what it would cost and what is still unknown. Nothing here has been tried in Azure.

## Mapping

| Local | Azure |
|---|---|
| Cases API, Triage API, MCP server (internal only) | Azure Container Apps, with its managed Dapr |
| Audit function | The same Container Apps environment |
| Dapr pub/sub on Redis | Azure Service Bus, Standard tier (Basic has no topics) |
| Dapr state store on Redis | Azure Cosmos DB |
| Ollama | Azure OpenAI |
| Keycloak | Microsoft Entra ID |
| React front end | Azure Static Web Apps |
| Azurite | Azure Table Storage |
| Aspire dashboard | Log Analytics / Application Insights |

## Cost estimate

Retail prices for Spain Central from the [Azure Retail Prices API](https://prices.azure.com/api/retail/prices),
checked on 2026-12-17, without taxes. The free grants come from third-party summaries and documentation: confirm them
on the official pricing pages before relying on them. The totals are rough
estimates for very little traffic, not a quote.

| Service | Price |
|---|---|
| Container Apps | Free up to 180,000 vCPU-seconds, 360,000 GiB-seconds and 2 million requests a month; then per use |
| Service Bus Standard | About €9 a month while the namespace exists |
| Cosmos DB | Free tier: 1,000 RU/s and 25 GB |
| Azure OpenAI (`gpt-4.1-mini`) | About €0.0004 per 1K input tokens and €0.0015 per 1K output tokens; roughly €0.003 per case (not measured) |
| Static Web Apps, Entra ID | Free plans are enough |
| Container images | Free as public images on GitHub Container Registry; Azure Container Registry Basic is about €4.6 a month |

| Scenario | Estimate |
|---|---|
| Deploy, show it, delete everything | Under €1 per session |
| Online, scaling to zero when idle (slow first request) | €10–15 a month |
| Online and always on | €40–55 a month |
| Ollama hosted in Azure instead of Azure OpenAI | Over €120 a month |

Azure budgets send alerts but do not stop spending.

## Open questions

Check these before anything else:

- The [transactional outbox](adr/0009-transactional-outbox.md) on Cosmos DB: a transaction must stay in one logical partition.
- Whether the Dapr version managed by Container Apps supports the outbox.
- Whether the subscription can deploy Azure OpenAI; free and student subscriptions may not.

## Work left

- Azure OpenAI as a second `IChatClient` provider, evaluated with the [same suite](evaluation.md).
- Token validation and roles for Entra ID, and sign-in from the front end.
- Dapr components for Service Bus and Cosmos DB, and managed identities instead of keys.
- `azd` infrastructure, with the MCP server not exposed to the internet.
