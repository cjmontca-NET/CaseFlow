# ADR 0008 — The procedure catalogue as an MCP server

**Status:** accepted

## Context
The triage agent got the catalogue as in-process function-calling tools. That ties the catalogue to one service: another agent, a second service or an IDE cannot use it without copying code. The Model Context Protocol (MCP) is the standard way to offer tools to AI clients.

## Decision
- A new service, `CaseFlow.Procedures.Mcp`, serves the catalogue over MCP (streamable HTTP at `/mcp`) with two read-only tools, `ListProcedures` and `GetProcedureRequirements`, built with the official `ModelContextProtocol.AspNetCore` SDK. The tool names are the ones the agent already used, so its instructions did not change.
- The catalogue data moves to a small shared library, `CaseFlow.Procedures`. The MCP server publishes it; Triage still reads it directly for its guardrails (`ProcedureCatalog.Find`), because deciding what a code means is not something to ask a model or the network.
- `TriageAgent` takes an `IProcedureToolSource`. In the service it is `McpProcedureTools`, an MCP client that opens on first use, keeps the connection and caches the tool list; if the server is not up the triage fails and Dapr redelivers the event. Unit tests and the evaluation suite use `LocalProcedureTools`, the same catalogue in process, so they need no server.
- Aspire starts the server (`procedures-mcp`) and the triage service waits for it. The endpoint is resolved by service discovery (`http://procedures-mcp/mcp`).
- The server is **stateless** (no sessions, no server-to-client stream): the catalogue is read-only, so each call stands alone and the server can scale out.
- An IDE or any MCP client can use the same catalogue. `.mcp.json` points Claude Code at `http://localhost:5180/mcp`, the port of `dotnet run --project src/Services/Procedures/CaseFlow.Procedures.Mcp`.

## Consequences
- ✅ One catalogue, many consumers, and a real MCP client and server in the demo, tested together: the unit test starts the server on a free port and the agent reads the catalogue through it.
- ✅ The rest of the triage did not change: the workflow (ADR 0007) and the guardrails only see tools.
- ⚠️ One more service to run, and a network hop on the first case after start-up (later cases reuse the tool list).
- ⚠️ No authentication yet. The server is read-only and exposes data that is public in the demo, but it must be protected, like the other APIs, before any deployment (roadmap: AuthN/AuthZ).
- ⚠️ Case lookup is not exposed: it would give access to citizens' data and needs authorisation first.
