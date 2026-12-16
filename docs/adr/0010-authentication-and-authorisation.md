# ADR 0010 — Authentication and authorisation

**Status:** accepted

## Context
Anyone who could reach the APIs could read every case, with names and emails, and review it. The event endpoints were open too: a forged `case-triaged` message would have decided a case.

## Decision
- **OpenID Connect, not tied to a provider.** The APIs validate JWT access tokens from `Auth:Authority` for the audience `caseflow-api`, and read roles from a flat `roles` claim. Locally the provider is Keycloak, started by Aspire with a demo realm; in Azure it is meant to be Entra ID, whose app roles use the same claim.
- **Two roles.** A `citizen` submits cases and reads only their own. A `civil-servant` lists, reads, reviews and tries the triage preview. A case records who submitted it (`SubmittedBy`).
- **Someone else's case is `404`,** not `403`, so its existence is not revealed.
- **The reviewer's name comes from the token.** It is no longer a field of the request.
- **Event endpoints accept only their Dapr sidecar,** using Dapr's app API token (`APP_API_TOKEN`). Aspire generates one per run and gives it to each app and sidecar. Without a configured token every call is refused.
- **The front end** signs in with the authorization code flow and PKCE (`oidc-client-ts`), and sends the access token with each call. Roles only decide what the screens show; the APIs check them again.
- **Tests** use a fake identity provider that publishes metadata and signs real tokens, so CI needs no Keycloak.

## Consequences
- ✅ Personal data needs a token and the right role, and events cannot be forged from outside.
- ✅ Moving to another provider is configuration.
- ⚠️ The demo realm has users whose password is their name, and a password-grant client (`caseflow-cli`) for `requests.http`. They are for a local machine only and must not be deployed.
- ⚠️ Local traffic is HTTP; HTTPS metadata is required outside Development.
- ⚠️ The MCP server (ADR 0008) has no authentication yet: it serves only the public procedure catalogue.
- ⚠️ Cases stored before this change have no owner: only civil servants can read them.
