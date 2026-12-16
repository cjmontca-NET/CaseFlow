# ADR 0011 — Central audit trail in an Azure Function

**Status:** accepted

## Context
A public administration must be able to say who did what to a case, and when. The case keeps a short history for its screens, but that is part of the data a service can overwrite, and a human review published no event at all.

## Decision
- **An Azure Function (isolated worker), `CaseFlow.Audit.Functions`, is the one consumer for audit.** It records the submission (who), the AI triage (`ai-agent`) and the human review (the civil servant in the token).
- **Status changes are events now:** `CaseStatusChangedIntegrationEvent` on `case-status-changed`, published by the transactional outbox (ADR 0009). Dapr sets the outbox topic per state store component, so `statestore-status.yaml` is a second component over the same Redis and keys, with its own topic. `case-submitted` now also carries who submitted.
- **Delivery through Dapr, over HTTP.** The function has HTTP triggers and declarative Dapr subscriptions, so the broker stays a YAML choice. It accepts events only with its sidecar's app API token (ADR 0010).
- **Append-only storage in Table Storage** (Azurite locally): partition = case, row = event id. There is no update or delete, and a redelivered event is not recorded twice.
- **Reading** is `GET /audit/{caseId}`, for civil servants only. Functions runs no authorisation middleware for this, so the function authenticates the token and checks the role itself.
- **Aspire** runs Azurite and the function (`dotnet run`, which starts the Functions host). Azurite's ports are not proxied: through Aspire's proxy, connections were refused after a few seconds.

## Consequences
- ✅ One place answers who did what, fed by events that cannot be lost between saving and publishing.
- ✅ The integration tests follow a case from submission to review and read its trail.
- ⚠️ Running it needs Azure Functions Core Tools (`func`) on the PATH, also in CI.
- ⚠️ Eventually consistent: an entry appears shortly after the change. Order comes from the event time.
- ⚠️ "Append-only" is what the code does, not a guarantee of the storage: whoever holds the account key can change entries. In Azure it needs a narrower identity, and immutable storage if that matters.
- ⚠️ The function is another consumer of `case-submitted`; nothing else changed in Triage.
