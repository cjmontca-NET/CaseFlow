# ADR 0001 — Use Dapr for state and messaging

**Status:** accepted

## Context
The services must run locally on a laptop and in Azure without code changes. Locally there is no Service Bus or Cosmos DB.

## Decision
Use Dapr building blocks (`state`, `pubsub`) behind application ports (`ICaseRepository`, `IEventPublisher`). Infrastructure is chosen in YAML components: Redis locally, Azure Service Bus + Cosmos DB in the cloud.

## Consequences
- ✅ Same code in every environment; infrastructure swap is a config change.
- ✅ At-least-once delivery and retries out of the box → handlers must be idempotent (they are).
- ⚠️ Extra sidecar process and a dependency on the Dapr runtime.
- ⚠️ Publishing after saving is not atomic → transactional outbox is on the roadmap.
