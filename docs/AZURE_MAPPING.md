# Azure mapping

This is a mapping, not a deployment. Nothing in this file is built: the repository contains no
infrastructure code, no Azure account is used, and every claim about Azure below is a design
statement about where each part of the POC would go. Azure service names are deployment targets
and are named plainly.

## Component to service

| POC component | Azure service | What changes | What stays |
|---|---|---|---|
| Api (`src/Api`) | App Service or Container Apps | Configuration comes from app settings and Key Vault references instead of `dev.sh` exports; HTTPS and a custom domain terminate at the platform; more than one instance needs the shared state rows below | Minimal APIs, handler chain, problem+json, middleware, contracts, every route |
| Web static build (`web/dist`, full-mode build) | Static Web Apps, or Storage static website behind Front Door | The Vite dev proxy for `/api` becomes a route to the Api (a linked backend or a Front Door rule); security headers (the Api sets them only on its own responses) are set at the edge | The React app, RTK Query, the contract-generated types |
| MockErp (`src/MockErp`) | The real ERP endpoint | The mock retires; `MOCKERP_URL` (`ErpOptions`) and the OAuth2 credentials point at the real gateway; the `Mock`-prefixed programs are replaced by the real programs and fields (`docs/PLATFORM_NOTES.md`) | `IErpClient` and `MiErpClient`, the resilience pipelines, the integration log handler, the resumable dispatch |
| SQLite (`.run/northwoods.db`, `src/Api/Data`) | Azure SQL Database | Swap the EF Core provider, regenerate migrations for SQL Server, replace the SQLite-specific bits (WAL pragma, `INSERT OR IGNORE` in the control-number sequences, the variance report SQL) | Entities, `AppDbContext` mapping, repositories, unit and integration tests' intent |
| Outbox table and in-process dispatcher (`src/Api/Outbox`) | Keep the `Outbox` table; run the dispatcher as a Container Apps job or a WebJob. Service Bus as the hand-off when more than one consumer needs the event | The dispatcher leaves the web process; the conditional claim already prevents two workers taking one row | The outbox table as the source of truth, recorded steps, look-before-create resume (ADR-0007) |
| EDI inbox and outbox folders (`edi/inbox/{partner}`, `edi/outbox/{partner}`) | Blob Storage with the SFTP endpoint; Logic Apps X12 with an Integration Account is the alternative | The watcher polls a container instead of a folder; partners connect by SFTP; with Logic Apps the envelope handling moves into the managed connector | `src/Edi`, partner profiles, mapping, acknowledgments, golden files, the variance guard |
| Integration log and trace ids (`IntegrationLog`, `traceparent`) | Application Insights | Export traces and logs with OpenTelemetry; the table becomes a view over the store, with retention and sampling | W3C trace context from the browser through the outbox row to the ERP call |
| `.run/secrets.env` and the admin token (`dev.sh`, `Security/AdminToken.cs`) | Key Vault with managed identity | No generated token printed to a console; the ERP credentials and the events secret are Key Vault secrets read by the Api's identity | The idea of a per-dealer token for MCP clients, issued by the platform instead of derived |
| Demo sign-in (`POST /api/v1/sessions`) | Entra ID (B2B) | A real identity provider replaces the email-only sign-in; the groups map to the same `buyer` and `ops` roles | Roles, the `Ops` policy, customer scoping from a claim |
| In-memory agent rate limiter, sessions, breaker state, and the price cache table | Azure Cache for Redis | Shared counters, session store and cache across instances | The cache key (customer, ship-to, warehouse, product, unit, currency, quantity), TTL and the `live`, `cache`, `stale` labels |
| MCP server over stdio (`src/McpServer`) | A hosted MCP endpoint behind API Management | Remote transport, subscription keys or OAuth at the gateway, per-client quotas | The tool layer, its gate, the audit log, no submit tool (ADR-0008) |
| GitHub Actions (`.github/workflows`) | Keep it, add deploy stages | Add environments, OIDC to Azure, a deploy job per component and smoke tests | Build, test, lint, gitleaks and dependency audit stages |

## What would not change

- `src/Domain`: the rules engine, pricing, cart, order records and the handler chain contracts have
  no web, database or cloud reference.
- `src/Edi`: the X12 library has no dependency at all and already runs in the browser.
- The handler chain and its extension model (`src/Api/Handlers`).
- The contracts in `contracts/`, which stay the source of truth; the generated web types follow.
- The tests: the Domain, Edi and integration suites describe behaviour, not hosting, and the
  provider swap is the first thing they would be run against.

## Order of work

1. Move the database: Azure SQL provider, regenerated migrations, the integration tests run
   against it in CI.
2. Put the Api and the static web build on their services behind HTTPS, with Key Vault for the
   ERP credentials and the events secret, and Application Insights for traces and logs.
3. Replace the demo sign-in with Entra ID and keep the two roles and the customer claim.
4. Point `MiErpClient` at the real ERP gateway in a test tenant, retire the mock for that
   environment, and move the dispatcher to its own job.
5. Move EDI files to Blob Storage and SFTP, host the MCP endpoint behind API Management, add
   Redis when a second instance appears, and add the deploy stages to CI.
