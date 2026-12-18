# Architecture

## Purpose

This is a proof of concept of one slice of a B2B building-materials dealer platform: a buyer
configures an entry door, sees a contract price, fills a cart and places an order that reaches an
ERP. Web orders, EDI purchase orders and agent-prepared carts share one order pipeline, so the
same rules, the same ERP hand-off and the same ops console cover all three. It runs offline on one
laptop, with deterministic synthetic data, and a browser-only preview runs the storefront without
any server.

The mission it proves, as duty to evidence:

| Duty | Evidence in this repository |
|---|---|
| E-commerce development (C#/.NET, TypeScript, React) | Storefront, Api, handler chain |
| ERP integrations | ERP adapter with timeouts, retry, circuit breaker, price cache, outbox, resumable dispatch (ADR-0007) |
| CPQ accuracy | Configurator rules engine with explanations, price breakdown, rule tests |
| EDI onboarding | X12 library, partner profiles, certification fixtures, price-variance guard |
| Customer-facing AI | Guarded MCP and WebMCP tools, audit log, evals, no submit tool (ADR-0008) |
| Production support and RCA | Ops console, fault injection (chaos), RCA-001 |
| Quality and security | Tests, CI, threat model, secret scanning, dependency audit |
| Documentation | ADRs, runbook, walkthroughs |

## System context

```mermaid
flowchart LR
  subgraph browser["Browser"]
    spa["Storefront and ops console<br/>React, RTK Query<br/>web/src"]
    webmcp["WebMCP tools<br/>web/src/agent"]
  end
  subgraph api["Api (minimal APIs, :5080)"]
    http["Endpoints and middleware<br/>src/Api/Endpoints, Http, Security"]
    chain["Handler chain<br/>src/Domain/Handlers, src/Api/Handlers"]
    pricing["Pricing and inventory<br/>cache, time budgets, breaker"]
    outbox["Outbox dispatcher<br/>BackgroundService"]
    ediproc["EDI processor and inbox watcher"]
    agent["Agent tool layer<br/>src/Api/Agent"]
    ops["Ops endpoints<br/>log, outbox, chaos, reset"]
  end
  sqlite[("SQLite<br/>.run/northwoods.db")]
  erp["MockErp (:5090)<br/>OAuth2 token, MI-style execute,<br/>chaos, ship events"]
  folders[/"edi/inbox and edi/outbox<br/>one folder per partner"/]
  mcp["src/McpServer<br/>stdio"]
  client["External MCP client"]
  subgraph preview["Preview mode (GitHub Pages, no Api)"]
    local["Local backend and service worker<br/>web/src/backend/local, web/public/sw.js"]
    wasm["Domain.Wasm<br/>rules and pricing"]
  end

  spa -->|"/api/v1, traceparent, XSRF header"| http
  webmcp --> http
  http --> chain
  http --> pricing
  http --> ops
  http --> agent
  chain --> pricing
  chain --> sqlite
  outbox --> sqlite
  pricing --> sqlite
  pricing -->|"erp-read client"| erp
  outbox -->|"erp-write client"| erp
  erp -->|"ship and invoice events"| http
  folders --> ediproc
  ediproc --> chain
  ediproc --> folders
  ops --> sqlite
  agent --> sqlite
  client --> mcp
  mcp -->|"HTTP, dealer token"| http
  spa -.->|"preview build"| local
  local --> wasm
```

## Components

**Domain** (`src/Domain`). Plain C# with no web or database reference: the seed snapshot
(`Seed/*.json`), catalog, contract pricing and price breaks (`Pricing`), the entry-door rules
engine (`Configurator/EntryDoor`, `Configurator/Rules`), cart and order records, and the handler
chain contracts (`Handlers`: `IHandler`, `HandlerBase`, `HandlerChainBuilder`). `Preview/` holds
the entry points `Domain.Wasm` exposes to the browser.

**Api** (`src/Api`, `Program.cs`). ASP.NET Core minimal APIs, one static `Map*` class per route
family in `Endpoints/`, EF Core over SQLite (`Data/`, migrations in `Data/Migrations`). Middleware
in `Http/` (security headers, anti-forgery, dealer-token scope, problem details) and the demo
authentication in `Security/`. Contracts are written first in `contracts/storefront.openapi.yaml`
(version 0.6.0).

**Handler chain** (`src/Domain/Handlers`, `src/Api/Handlers`). `ValidateCart` (500),
`RepriceFromErp` (600), `ApplyPoRules` (700), `PersistOrder` (800), `EnqueueOutbox` (900) and the
extension `src/Api/Extensions/RequireJobNameForLakeside` (650). Handlers are transient; each
submit builds a fresh chain (`OrderEndpoints.SubmitAsync`, `EdiInboundProcessor`). ADR-0003.

**Pricing and the ERP client** (`src/Api/Pricing`, `src/Api/Erp`). `PriceService` and
`InventoryService` answer from a cache row younger than 30 s (`source: cache`), else from the ERP
(`live`), else from the last row (`stale`). `MiErpClient` is the only code that speaks the MI-style
wire format. It uses two named HTTP clients (`ErpServiceCollectionExtensions`): `erp-read` (350 ms
per attempt, 800 ms total, two retries, circuit breaker) and `erp-write` (3 s, no retry).
`IntegrationLogHandler` writes one log row per attempt. ADR-0004.

**Outbox dispatcher** (`src/Api/Outbox`). `EnqueueOutbox` writes the outbox row in the order's
transaction; `OutboxDispatcherService` (a `BackgroundService`) claims due rows and
`OutboxDispatcher` delivers them step by step, looking before it creates. ADR-0002, ADR-0007.

**EDI** (`src/Edi`, `src/Api/Edi`, `edi/`). `src/Edi` is a dependency-free X12 004010 library:
`X12/` (segment reader, writer, delimiters), `Envelope/` (parser and validator with X12 codes),
`Documents/` (850 reader, 856 and 810 writers), `Acknowledgments/` (997, 855), `Partners/`,
`Mapping/`, `Pipeline/`, `Certification/`, `Labels/Sscc18.cs`. `src/Api/Edi` wires it to files, the
database and the chain (`EdiInboxWatcher`, `EdiInboundProcessor`, `ErpEventHandler`). The one demo
partner, `BIGBOX`, is configuration in `edi/partners`. ADR-0006.

**Agent tool layer** (`src/Api/Agent`, `src/McpServer`, `web/src/agent`). Seven tools behind a
gate (kill switch, customer scope, rate limit, validation, one audit row per call). Three doors
lead to the same tools: HTTP under `/api/v1/agent`, the stdio MCP server, and the WebMCP tools the
page registers. There is no submit tool. `docs/AGENT_SAFETY.md`, ADR-0008.

**Ops** (`src/Api/Endpoints/OpsEndpoints.cs`, `OpsEdiEndpoints.cs`, `OpsAgentEndpoints.cs`,
`web/src/pages/OpsPage.tsx`). Integration log, outbox with retry, chaos controls, demo mode, ERP
order list, ship button, EDI documents, agent settings and audit, and the transactional reset.

**MockErp** (`src/MockErp`). An unaffiliated mock of an MI-style ERP interface: `Auth/` (OAuth2
password and client-credentials grants), `Mi/ExecuteEndpoint` (programs and transactions),
`Orders/ErpStore` (in-process memory, lost on restart), `Chaos/` (latency, error rate, down,
one-shot lost Confirm), `Events/` (ship and invoice events posted to the Api). Contract:
`contracts/mockerp.openapi.yaml` (0.4.0).

**Web** (`web/src`). React, TypeScript, Vite, RTK Query (`api/storefrontApi.ts`), CSS modules.
Pages in `pages/`, the screen registry in `app/screens.ts`, the backend seam in `backend/`.

**Domain.Wasm and preview** (`src/Domain.Wasm`, `web/src/backend/local`, `web/src/preview`,
`web/scripts/write-sw.mjs`). The same Domain and Edi code compiled to WebAssembly, a local backend
over seed JSON and `localStorage`, and a hand-written service worker. ADR-0005,
`docs/PREVIEW_MODE.md`.

## Request flows

### Configure, price, cart, order, outbox, ERP

1. The configurator page posts the selections to `POST /api/v1/configurator/entry-door/validate`
   (`ConfiguratorEndpoints`). `EntryDoorRules` returns the valid options, explanations for the
   ones it refuses, the bill of materials and, when signed in, a price with its breakdown.
2. Prices come from `PriceService.TryGetAsync`: cache row, else `erp-read` call
   (`MockPricingMI`), else the stale row. The answer carries `source` and `asOf`.
3. The buyer adds the configured line to the cart (`POST /api/v1/carts/current/cartlines`).
   Every cart read reprices the lines (`CartPresenter`).
4. Checkout posts `POST /api/v1/orders` with an `Idempotency-Key` header, a PO number, an optional
   job name and notes. `OrderEndpoints.SubmitAsync` builds the chain and runs it.
5. `ValidateCart` checks the cart, `RepriceFromErp` prices every line again (a stale price marks
   the order for confirmation at dispatch, no price fails the submit with 503), `ApplyPoRules`
   checks the PO number, job name and notes (a Web-source order for Lakeside must give a job name
   through the 650 extension; Agent and EDI orders pass through it unchecked), `PersistOrder`
   writes the order in a transaction and `EnqueueOutbox` writes the
   outbox row in the same one and wakes the dispatcher.
6. The route answers `202 Accepted` with status `Queued`. The order page polls.
7. `OutboxDispatcherService` takes the oldest due row. `OutboxDispatcher` asks the ERP for a batch
   with the web order number as `CUOR`, creates the batch head if none exists, adds the missing
   lines, and sends Confirm on `erp-write`, recording the step after each ERP answer.
8. On success the order becomes `Submitted` with its ERP order number. When the mock ships it
   posts events to `POST /api/v1/internal/erp-events` and `ErpEventHandler` moves the order to
   `Shipped` and `Invoiced`. After the configured attempts (5) the outbox row is `Failed` and the
   order `DeadLettered`; ops can retry it.

### ERP down and recovery

1. Ops sets latency, then `down`, in the chaos controls (`PUT /api/v1/ops/chaos`, proxied to the
   mock's `/_chaos`). Price reads time out, retry, and open the breaker; the page shows the stale
   or cached price with its time.
2. A checkout still answers `202 Queued`: the order and the outbox row are local writes. The
   dispatcher fails with `ErpUnavailableException`, records the failure, and backs off from 2 s
   doubling to 30 s with jitter (`OutboxOptions.DelayFor`).
3. When ops lifts `down`, the next attempt succeeds, the breaker closes after its break time, and
   the order becomes `Submitted` with exactly one ERP order.
4. With pre-fix mode on (`PUT /api/v1/ops/demo-mode`) and the one-shot `timeoutAfterCommit` chaos,
   a retry forgets its progress and creates a second ERP order: the RCA-001 defect, kept as a
   reproduction (`docs/RCA-001-duplicate-order-on-retry.md`).

### EDI 850 inbound, 997 and 855, ship, 856 and 810

1. A file lands in `edi/inbox/BIGBOX` (or ops uses "Drop a fixture", `POST
   /api/v1/ops/edi/inbox/{partnerId}`). `EdiInboxWatcher` polls every second and hands each
   stable file to `EdiInboundProcessor`.
2. `SegmentReader` takes the delimiters from the ISA; `EnvelopeValidator` checks control numbers,
   counts and ids and returns X12 codes. An unreadable ISA stores the document as `Rejected` with
   no 997.
3. The processor stores the inbound document, allocates control numbers and stores the 997 in one
   transaction, then writes `edi/outbox/BIGBOX/<timestamp>-997-<st>.edi`.
4. `PurchaseOrderMapper` resolves each line (cross-reference, unit map, contract price) and
   compares the PO price with the contract price against the partner's tolerance
   (`edi/partners/BIGBOX.json`: 2 %, `accept-at-contract`, `po` inside the tolerance; a profile
   without `withinTolerancePrice` acknowledges the contract price, ADR-0009). Variance rows go to
   `EdiLineVariances`.
5. Accepted lines go through the same handler chain with `source: EDI` and the idempotency key
   `edi:{partner}:{po}:{ISA13}`. The processor stores and writes the 855 (`AD`, `AC` or `RJ`). A
   duplicate PO is answered with an `RJ` 855 and creates nothing.
6. Ops presses ship on the ERP order (`POST /api/v1/ops/erp-orders/{orderNo}/ship`). The mock
   posts `shipped` and `invoiced` events; `ErpEventHandler` allocates SSCC-18 labels and stores
   and writes the 856 and the 810.

### Agent reorder through MCP, then a person submits

1. An external MCP client starts `src/McpServer` with `API_URL` and `DEALER_TOKEN`.
2. `search_products`, `get_price_and_availability`, `get_cart` and `list_recent_orders` call
   `/api/v1/agent/*` with the dealer token (`DealerTokenScopeMiddleware` refuses it elsewhere).
3. `set_cart_lines` validates the whole request against a copy of the cart (`AgentCartEditor`),
   applies it, and marks the cart agent-prepared. Every call writes one `AgentAudit` row.
4. The buyer opens the cart in the storefront, which shows "Agent-prepared cart: review before
   submitting.", reviews it and submits it as in the first flow. The order's source is `Agent`.
5. The offline demo of this flow is a replay of an authored transcript (`./agent-replay.sh`,
   `AgentReplayRunner`), shown under the "Replay" badge. No model runs in the demo.

## Cross-cutting

- **Auth and roles.** A demo sign-in (`POST /api/v1/sessions`, an email, no password) issues an
  HttpOnly `nw.session` cookie. Roles are `buyer` (scoped to one customer) and `ops` (policy
  `Ops`). The admin bearer token acts as the ops user; a dealer token acts as that customer's
  first buyer on `/api/v1/agent` only. `src/Api/Security`, `docs/SECURITY.md`.
- **Errors.** Every error is `application/problem+json` with a `traceId`
  (`Http/ProblemDetailsConfiguration.cs`); validation failures list fields.
- **Trace ids.** The browser builds a W3C `traceparent` per request (`web/src/lib/trace.ts`,
  `web/src/backend/httpBackend.ts`). ASP.NET Core makes it the request's `Activity`;
  `EnqueueOutbox` stores it on the outbox row and the dispatcher reopens it, so the browser
  request, the order timeline and every ERP attempt share one id. `HttpClient` propagates the
  header to the mock; the mock keeps no log.
- **Theme.** Colours are `--color-*` custom properties (`web/src/index.css`) with a light and a
  dark value. `web/src/app/theme.ts` sets `<html data-theme>` to the effective theme (the stored
  `northwoods-theme` choice, else the system scheme) before React mounts and on scheme changes;
  the header's `ThemeToggle`, a sun/moon switch, pins the choice. Both modes use it.
- **Resilience.** Time budgets, retry with jitter, circuit breaker, price cache with a 30 s TTL
  and stale fallback, outbox with backoff and dead letter, resumable dispatch.
- **Integration log.** One `IntegrationLog` row per ERP attempt (program, transaction, status,
  outcome, duration, trace id, web order number), listed at `GET /api/v1/ops/integration-log`.
- **Idempotency key.** `POST /api/v1/orders` requires `Idempotency-Key` (8 to 128 characters);
  the same key for the same customer answers the same order. EDI derives its own key.

## Modes

| | Full mode | Preview mode |
|---|---|---|
| Run with | `./dev.sh` (MockErp 5090, Api 5080, web 5173) | GitHub Pages, or `scripts/build-preview.sh` |
| Router | browser router | hash router |
| Backend | `httpBackend` over the Api | `backend/local` over seed JSON and `localStorage` |
| Rules and prices | Api (`Domain`) | `Domain.Wasm`, the same code |
| Orders | handler chain, outbox, ERP mock | stored in the browser, numbers `P-000001`, no ERP |
| Offline | needs the three processes | service worker precaches the shell |
| Real screens | all but Quote outcomes (`web/src/app/screens.ts`) | catalog, product, configurator, EDI playground, What is real |
| Concept screens | Quote outcomes (`/insights/quote-outcomes`): cohort math over a synthetic fixture, no quote ledger | the same page, the same fixture |
| Everything else | Real | Simulated and labelled |

The preview has no Api, no agent lane and no ops console beyond a sentence that it needs the
full version.

## Data

SQLite in WAL mode, `DATABASE_PATH` (`dev.sh` uses `.run/northwoods.db`), created and seeded by
`DatabaseSeeder`. Table names are the `ToTable` names in `src/Api/Data/AppDbContext.cs`.

| Table | Purpose |
|---|---|
| `Customers`, `ShipTos`, `Users`, `Warehouses`, `Settings`, `Products` | Seeded reference data and storefront settings (agent kill switch, WebMCP flag) |
| `Carts`, `CartLines` | One current cart per buyer, with the agent-prepared mark |
| `Orders`, `OrderLines`, `OrderEvents` | Orders from every source and their timeline |
| `Outbox` | Delivery queue and per-step progress; the source of truth for dispatch |
| `PriceCache` | Last ERP price answers, keyed by customer, ship-to, warehouse, product, unit, currency and quantity (a unique index) |
| `InventoryCache` | Last ERP availability answers, keyed by product |
| `IntegrationLog` | One row per ERP attempt |
| `EdiDocuments`, `EdiLineVariances` | Inbound and outbound X12 documents and price variances |
| `EdiControlNumbers`, `EdiSsccSerials` | Per-partner ISA, GS, ST and SSCC serial sequences |
| `AgentAudit` | One row per tool call |

Sessions, the rate limiter and the breaker state are in process memory.

## Repository layout

```
contracts/          storefront.openapi.yaml, mockerp.openapi.yaml (source of truth)
src/Domain/         seed, catalog, pricing, configurator rules, cart, order, handler chain
src/Edi/            X12 library, partner profiles, certification scenarios, SSCC-18
src/Domain.Wasm/    browser WebAssembly build of Domain for preview mode
src/Api/            HTTP API, EF Core + SQLite, outbox, EDI processor, agent tools, ops
src/MockErp/        ERP mock: OAuth2, MI-style execute, chaos, ship events
src/McpServer/      MCP server over stdio
web/                React storefront and ops console
edi/                partner profiles, fixtures, per-partner inbox and outbox folders
evals/              recorded agent tasks
reports/            edi_price_variance.sql
tests/              Domain.Tests, Edi.Tests, Api.IntegrationTests, e2e (Playwright), fixtures
scripts/            audit.sh, build-preview.sh, publish-wasm.sh, lib/toolchain.sh
docs/               this file, ADR/, DECISIONS, KNOWN_GAPS, runbook, walkthroughs
```

## Where to read next

- `docs/ADR/` for the decisions and `docs/DECISIONS.md` for the small ones.
- `docs/walkthrough/M0.md` to `M4.md` for how each milestone was built.
- `docs/PREVIEW_MODE.md` for the browser-only form.
- `docs/AGENT_SAFETY.md` and `docs/SECURITY.md` for the threat models.
- `docs/RUNBOOK.md` and `docs/RCA-001-duplicate-order-on-retry.md` for operations.
- `docs/AZURE_MAPPING.md` for how this maps to a deployment (a mapping only).
- `docs/PLATFORM_NOTES.md` for what the real platforms document and how the POC differs.
- `docs/KNOWN_GAPS.md` for what is not built.
