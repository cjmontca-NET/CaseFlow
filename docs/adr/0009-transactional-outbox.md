# ADR 0009 — Transactional outbox for `case-submitted`

**Status:** accepted

## Context
`Cases API` saved the case and then published `CaseSubmittedIntegrationEvent`. A crash or a broker failure between the two left a case in `Submitted` that nobody would ever triage.

## Decision
Use the outbox built into the Dapr state store building block.

- `ICaseRepository.AddAsync` takes the new case and its event together. `IEventPublisher` is gone: the Cases service has no other event to publish.
- The Dapr adapter runs one state transaction with two operations on the same key: the case snapshot, and an **outbox projection** that is not stored but published. The projection is our integration event, so the message has the same shape as before and Triage did not change.
- The state store component sets `outboxPublishPubsub` and `outboxPublishTopic`. The topic is configuration now, not code; a test checks that it matches `Topics.CaseSubmitted`.
- The projection needs `contentType: application/json`, or the event is delivered as `text/plain` and the subscriber answers 415 (found by the integration tests).
- The case index (ADR 0006) stays outside the transaction and is written **first**: if the transaction fails, the listing skips an id with no case. Inside the transaction, concurrent submissions would conflict on its ETag and make whole transactions fail.

## Consequences
- ✅ A stored case is always announced, and a failed save announces nothing, with no table, poller or library of our own.
- ✅ The integration tests exercise it end to end: a case is only triaged if the outbox delivers its event.
- ⚠️ Delivery is at least once, as before: handlers stay idempotent.
- ⚠️ Dapr uses an internal topic on the same pub/sub, so publishing is asynchronous: `POST /api/cases` returns before the event reaches `case-submitted`.
- ⚠️ Dapr 1.19 leaves the `traceparent` of an outbox event empty (it only fills the older `traceid` field), so the triage showed up as a separate trace. The runtime copies the metadata of the stored operation into the cloud event, so `DaprCaseRepository` puts the current `traceparent` there and the trace is whole again. It relies on that runtime behaviour: check it when upgrading Dapr.
- ⚠️ `case-triaged` needs no outbox: Triage stores nothing, and if publishing fails Dapr redelivers `case-submitted`.
- ⚠️ Not verified on Azure. Cosmos DB only runs a transaction inside one partition and the outbox writes its own marker key, so the deployment step must check the partition key settings.
