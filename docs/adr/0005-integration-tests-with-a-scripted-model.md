# ADR 0005 — Integration tests run the real system with a scripted model

**Status:** accepted

## Context
Unit tests cover the domain and the agent in isolation, but not the HTTP contract, the Dapr subscriptions or the state store. The real model takes a minute or two per case on CPU and does not always answer the same, so it cannot sit inside a test run.

## Decision
`tests/CaseFlow.IntegrationTests` starts the AppHost with `Aspire.Hosting.Testing`, with real services, Dapr sidecars and Redis. Only the model is replaced: the AppHost accepts `ConnectionStrings:chat-model`, and the tests point it at a small fake Ollama server that answers by the JSON schema each step asks for. The tests use their own Dapr components (Redis database 1) and leave the front end out.

## Consequences
- ✅ Fast and repeatable, and the production code has no test-only model client.
- ✅ Model quality stays where it can be measured, in the evaluation suite.
- ⚠️ They need `dapr init`. Without Redis they are skipped; CI sets `CASEFLOW_REQUIRE_INTEGRATION` so that a skip cannot pass unnoticed.
- ⚠️ The fake follows the Ollama API and the agent's schemas, so it changes when they do.
