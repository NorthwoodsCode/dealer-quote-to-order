# Security

This is the security note for a demo that runs on one laptop. It says what is protected, what is
deliberately weak and why, and what production would do instead. Every statement names the file
that implements it. The agent lane has its own threat model in `docs/AGENT_SAFETY.md`.

## Scope and demo posture

The POC protects the things a reviewer can try to break in a demo: who may see which customer's
prices and orders, who may use the ops console, whether a browser call can be forged, whether an
EDI file or an agent can do more than it should. It is not a hardened deployment. These weaknesses
are deliberate, because the demo has to start in under a minute with no accounts and no network:

- **Sign-in has no password.** `POST /api/v1/sessions` takes an email and signs in any of the
  three seeded users (`src/Domain/Seed/users.json`). The demo needs to switch between a buyer and
  ops in one click. Production: an identity provider (`docs/AZURE_MAPPING.md`).
- **Plain HTTP on localhost.** The three services listen on `http://localhost` (`dev.sh`). The
  session cookie sets `Secure` only when the request is HTTPS (`Security/SessionCookie.cs`).
  Production: HTTPS only, HSTS at the edge.
- **The admin token is printed to the console.** `dev.sh` prints it and keeps it in
  `.run/secrets.env`; `./demo-reset.sh`, `./agent-replay.sh` and the browser tests use it, and the
  ops console signs in as the ops user instead. Production: no shared admin token, managed
  identity and a vault.
- **Dealer tokens are derived from the admin token.** The MCP client needs a credential that can
  be shown in a terminal, so `DealerTokens` derives one per customer and `dev.sh` prints them.
  They do not expire while the admin token stays the same.
- **No rate limit outside the agent lane, no lockout, no audit of sign-ins.**

## Trust boundaries

```mermaid
flowchart LR
  browser["Browser<br/>untrusted input"] -->|"cookie + XSRF header"| api["Api<br/>validates everything"]
  mcpclient["MCP client and model<br/>untrusted input"] -->|"dealer token"| mcpserver["McpServer"] -->|"dealer token"| api
  api -->|"OAuth2 bearer"| erp["MockErp<br/>separate process"]
  erp -->|"shared secret header"| api
  files["EDI files<br/>untrusted input"] --> api
  api --> db[("SQLite")]
```

| Boundary | Trusted side | Untrusted side |
|---|---|---|
| Browser to Api | The Api, after authentication and validation | Every header, cookie, body, query string and route value |
| Api to MockErp | The Api's client with its OAuth2 token | The ERP's answers (parsed against a contract; failures are `ErpUnavailable` or business errors) |
| MockErp to Api | `POST /api/v1/internal/erp-events` with `X-Erp-Events-Secret` | Anything else calling that route (401) |
| EDI folders and drop route | The profile in `edi/partners` | The file content, delimiters, ids, items and prices |
| MCP client to Api | The principal the Api authenticated from the dealer token | Tool arguments and any claim the model makes about who it acts for |

## Authentication and authorization as built

All in `src/Api/Security` and `src/Api/Http`:

- **Demo session.** Sign-in creates a random 256-bit session id held in memory by `SessionStore`
  for 12 hours and sets the `nw.session` cookie: `HttpOnly`, `SameSite=Lax`, `Path=/`, `Secure`
  on HTTPS. An unknown email answers 404 with the list route named. Restarting the Api ends every
  session.
- **Admin bearer token.** `DEMO_ADMIN_TOKEN`, or 48 hex characters generated at startup
  (`AdminToken`). It is compared in constant time and acts as the seeded ops user. When an
  `Authorization` header is present the cookie is ignored (`DemoAuthenticationHandler`).
- **Dealer tokens.** HMAC-SHA256 of the customer id keyed with the admin token, compared in
  constant time against every customer (`DealerTokens`). The principal is that customer's first
  buyer, marked `token_scope: agent`. `DealerTokenScopeMiddleware` answers 403 to such a principal
  on any path outside `/api/v1/agent`, so a dealer token cannot read the storefront cart, place an
  order or reach the ops routes.
- **Roles.** `buyer` is scoped to one customer by the `customer_id` claim (`CustomerScope`); cart
  and order queries filter by it, so one customer cannot read another's. `ops` has no customer.
  The `Ops` policy (`Security/Policies.cs`) requires the ops role and guards `/api/v1/ops/*` and
  `/api/v1/edi/*`.
- **Anonymous routes**, by design: health, settings, session options and sign-in, the product
  catalog, the configurator schema and validation, and `POST /api/v1/realtimeinventory`. Pricing,
  cart, orders and agent routes need a principal.
- **The ERP event route** is outside the browser model: constant-time secret comparison, and with
  no `ERP_EVENTS_SECRET` configured it answers 401 to everyone (`InternalEndpoints`).

## Request protection

- **Anti-forgery.** Double submit (`Http/AntiForgeryMiddleware.cs`): every response issues a
  readable 64-hex `XSRF-TOKEN` cookie when the request has none; any `POST`, `PUT`, `PATCH` or
  `DELETE` under `/api/` that is not bearer-authenticated must send the same value in
  `X-XSRF-TOKEN`, compared in constant time, else 400 problem+json. Bearer calls and the
  `/api/v1/internal` route are exempt. The web client sends the header (`web/src/api/xsrf.ts`).
- **Security headers.** On every Api response (`Http/SecurityHeadersMiddleware.cs`):
  `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`,
  `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`,
  `Cache-Control: no-store`. The MockErp sends its own set
  (`src/MockErp/Http/SecurityHeadersMiddleware.cs`), with `style-src 'unsafe-inline'` for its
  landing page. There is no HSTS header and no CSP on the HTML the Vite dev server serves; the
  static web build is not hardened in this repository (see Known weaknesses).
- **CORS.** None is configured. In full mode the browser reaches the Api through the Vite dev
  server's proxy for `/api` and `/health` (`web/vite.config.ts`), so the page and the Api share an
  origin, and no cross-origin browser call is allowed.
- **Input validation.** Every endpoint validates before it acts and answers a validation problem
  with the field names. Examples: email at most 254 characters and containing `@`; cart quantity
  1 to 9999; pricing 1 to 50 lines; `Idempotency-Key` 8 to 128 characters; PO number 1 to 20
  characters of letters, digits, spaces, dashes, slashes and dots; job name at most 30; notes at
  most 500; EDI partner id at most 32 and content at most 65,536 characters; ops list limits
  capped at 500; the agent caps below. Unknown products, units and ids answer 400 or 404, never a
  guess. The OpenAPI contract is the reference (`contracts/storefront.openapi.yaml`).
- **SQL.** All data access is EF Core LINQ or interpolated `ExecuteSqlAsync` calls, which EF turns
  into parameters (`Edi/EdiControlNumberService.cs`, `Edi/SsccAllocator.cs`). The two raw statements
  in `Data/DatabaseSeeder.cs` have no input. The variance report is a fixed query with a bound
  `@partnerId` (`reports/edi_price_variance.sql`). Catalog search escapes `LIKE` wildcards
  (`Catalog/LikePattern.cs`).
- **Errors.** Failures are `application/problem+json` with a `traceId`
  (`Http/ProblemDetailsConfiguration.cs`); unhandled exceptions go through the exception handler
  and are logged, and the response carries no exception text or stack trace. No test asserts the
  absence of a stack trace; this is stated from the code, which adds nothing but the trace id.
- **Size limits.** The Api sets no request-size limit of its own, so Kestrel's default applies;
  the explicit limits are the field and content limits above.

## Agent lane guardrails

Seven tools, six read-only and one consequential, no submit tool. Customer scope is taken from the
principal, never an argument. Quantity cap 500 per line, 25 lines per cart, 60 calls per minute
per caller, a kill switch in the ops console, one audit row per call whatever the outcome, product
text flagged `untrustedContent`, cross-customer reads answered 403 and audited. Full model,
controls and the tests that prove them: `docs/AGENT_SAFETY.md`; the decision is ADR-0008.

## EDI input handling

- **Tokenizer.** `SegmentReader.ReadDelimiters` takes the three delimiters from fixed positions in
  the 106-character ISA, requires them to be distinct and the 16 element separators to sit where
  X12 puts them, and ISA13 to be nine digits. `Split` is a single pass; an empty segment, a
  segment with no id or an unterminated last segment throws `EdiFormatException` with the offset
  (`src/Edi/X12`).
- **Malformed envelopes.** `EnvelopeValidator` never throws: it compares control numbers and
  counts and checks sender and receiver against the profile, and returns X12 acknowledgment codes
  that become the 997. An unreadable ISA stores the document `Rejected` with no 997. A processor
  exception moves the file to `failed/`.
- **Unknown items and units.** A part number with no cross-reference, or a unit the product does
  not sell, rejects that line with a reason in the 855 (`Mapping/LineMapper.cs`).
- **Price-variance guard.** The PO price is compared with the contract price against the
  partner's tolerance; beyond it the profile's action applies (`accept-at-contract`,
  `reject-line` or `hold`), inside it the profile's `withinTolerancePrice` says which price the
  855 names (ADR-0009), and the variance is recorded (`EdiLineVariances`).
- **Duplicates and purpose codes.** A duplicate PO creates nothing and is answered `RJ`; a BEG01
  other than `00` rejects every line.
- **Size.** The drop route and the playground accept at most 65,536 characters. The inbox watcher
  reads a file from disk without a size limit; the folder is local and trusted in the demo.

## Secrets and the repository

- The repository holds `.env.example` only. `dev.sh` writes the generated credentials to
  `.run/secrets.env` (folder mode 700, file mode 600, `umask 077`); `.run/` and `.env` are
  git-ignored.
- Gitleaks runs in CI (`gitleaks/gitleaks-action` in `.github/workflows/ci.yml`) and in
  `scripts/audit.sh`, which also checks a banned-terms list kept outside the repository, work
  markers and the demo labels.
- Dependency audit: `dotnet list package --vulnerable --include-transitive` fails CI on any
  finding, and `npm audit --audit-level=high` runs for the web package.
- Lock files are committed; CI restores in locked mode (`dotnet restore --locked-mode`, `npm ci`).
- All data is synthetic. Vendor names appear only in documentation, phrased as modeled on public
  documentation and not affiliated.

## Threat model summary

| Threat | Where | Mitigation in the POC | Production answer |
|---|---|---|---|
| Forged state-changing request from another site | Browser calls under `/api/` | Double-submit XSRF token, `SameSite=Lax`, no CORS | Same, plus HTTPS-only cookies and a CSP on the HTML |
| One customer reads another's prices or orders | Cart, order, pricing and agent routes | `customer_id` claim scoping on every query; agent cross-customer answers 403 and is audited | Same, plus tenant checks in the data layer and tests per route |
| A buyer reaches the ops console | `/api/v1/ops/*`, `/api/v1/edi/*` | `Ops` policy; the web `RequireOps` guard is only a convenience | Entra ID groups, step-up for destructive actions |
| Stolen demo or dealer token | Admin token, dealer tokens | Constant-time compare, dealer token limited to `/api/v1/agent`, token never written by the Api | Short-lived, revocable, per-client credentials from a vault |
| Duplicate order from a retry | Submit, dispatcher | `Idempotency-Key`, resumable dispatch, one ERP order (ADR-0007) | Same, plus a dead-letter alert |
| Agent over-orders or leaks across tenants | Agent tools | Caps, rate limit, kill switch, scope from principal, no submit tool | Per-client quotas at an API gateway, longer audit retention |
| Prompt injection in catalog text | `search_products` results | Flagged `untrustedContent`, standing note, bounded damage | Content moderation on catalog edits, output review |
| Malformed or hostile EDI file | Inbox and drop route | Strict ISA reading, envelope validator with X12 codes, 64 KB drop limit, `failed/` folder | Size limits on the SFTP landing zone, virus scanning, partner allow-list |
| Price tampering through EDI | 850 prices | Contract price lookup and variance guard per partner | Same, with approval workflow for held documents |
| Forged ERP event | `/api/v1/internal/erp-events` | Shared secret in constant time; 401 when unset | Private networking and signed events |
| Secrets committed to git | Repository | `.env.example` only, gitleaks in CI and audit | Same, plus push protection |
| Vulnerable dependency | NuGet, npm | Audit step fails CI; locked restores | Dependabot, SBOM, image scanning |

## Known weaknesses

- Passwordless sign-in and an admin token in a console: by design for the demo; production answer
  above.
- No HTTPS, HSTS or CSP on the web server; no security headers on the static build.
  `docs/KNOWN_GAPS.md` records the deployment gaps; the production answer is the edge
  configuration in `docs/AZURE_MAPPING.md`.
- Sessions, the agent rate limiter and the breaker state are in process memory: a restart forgets
  them and two Api processes would not share them (`docs/AGENT_SAFETY.md`, open items).
- Dealer tokens never expire while the admin token stays the same.
- There is no rate limit on sign-in or on the storefront routes, and no request-size limit beyond
  Kestrel's default.
- The EDI inbox watcher has no file-size limit.
- The ops console's reset route is guarded only by the ops role; there is no confirmation token.
- `AllowedHosts` is `*` (`src/Api/appsettings.json`).
- No automated test asserts the absence of stack traces in error bodies.

## How to report

Open an issue on the repository's GitHub page with the steps to reproduce. This is a demo project
with no production data, so there is no private reporting channel.
