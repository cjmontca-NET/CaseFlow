# ADR 0006 — React front end and how cases are listed

**Status:** accepted

## Context
Citizens need to submit and follow a request, and civil servants need an inbox of the cases waiting for review. A Dapr state store is a key-value store: it cannot list keys (its query API is alpha and needs extra Redis modules).

## Decision
- `src/Web/caseflow-web`: React + TypeScript built with Vite; RTK Query for server state, polling while a case is being triaged; Vitest + Testing Library.
- The browser calls its own origin and the Vite server proxies to the two APIs, so there is no CORS configuration.
- The case ids are kept under one `case-index` key, updated with an ETag so that concurrent submissions do not overwrite each other. `GET /api/cases` reads them in bulk and filters in memory.

## Consequences
- ✅ The same code works on Redis and Cosmos DB.
- ⚠️ One ever-growing key that every submission writes to, and no paging: fine for a demo, not for production. A read model (for example a Cosmos DB query fed by domain events) would replace it.
- ⚠️ There is no authentication yet: anyone who can reach the API can list cases, names and emails included, and review them.
- ⚠️ The proxy is the development server's; a deployment needs a reverse proxy or static hosting with routing.
