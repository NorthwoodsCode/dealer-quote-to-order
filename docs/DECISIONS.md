# Decisions

Defaults chosen where the specification is silent, each with one line of reasoning
(operating rule 9). Newest at the bottom of each section. ADRs in `docs/ADR/` hold the
decisions that deserve a page.

## Repository and process

- **Spec files live in the git-ignored `docs/private/`.** Brandon's choice on 2026-12-10; the
  README says the specification is kept outside the repository.
- **Linux only, no PowerShell twins.** Brandon dropped every `.ps1` script on 2026-12-10; the demo
  runs from one Linux laptop.
- **Install-free toolchain guard in `scripts/lib/toolchain.sh`.** The scripts load nvm when it
  exists, run `nvm use` against `.nvmrc`, prefer `~/.dotnet`, and stop with a clear message on a
  major-version mismatch. They never install anything, so a wrong machine fails fast instead of
  being silently changed.
- **`setup.sh` installs only what the checked-out tree needs.** In M0 that is tool restore, NuGet
  restore and `npm ci`; Playwright browsers and the WebAssembly workload join when M1 and M1P need
  them, so the one-time network step never pulls unused tooling.
- **Milestone branches:** `m0-skeleton`, `m1-spine`, `m1p-preview`, `m2-hardening`, `m3-edi`,
  `m4-agent`, `m5-polish`.
- **`.claude/worktrees/` is git-ignored.** The coding assistant creates throwaway worktrees there
  for isolated agents; they are never part of the repository.
- **Tier: 2 to 3 days, so the build is M0, M1 and M1P.** Brandon reported about three days before
  the interview on 2026-12-10. The cut-line rule applies: whatever is finished 48 hours before the
  interview is the demo, and the last 48 hours are rehearsal only. The demo script therefore covers
  beats 1 and 2 (configure and price, order) plus the tablet preview; beats 3 to 5 are left out, not
  faked.
- **Hand-written rule waived for M1 (Brandon, 2026-12-10).** `HandlerBase.NextAsync` and
  `HandlerChainBuilder.Build` were stubbed with failing tests at stop one, as the spec requires.
  Brandon then asked the tool to write the two bodies because the build is a live-demo POC on a
  three-day tier. Recorded here, in `docs/KNOWN_GAPS.md` and in ADR-0003.
- **Hand-written rule waived for M3 (Brandon, 2026-12-11).** `SegmentReader.Split`,
  `Sscc18.CheckDigit` and `reports/edi_price_variance.sql` were stubbed with failing tests at stop
  one, as the spec requires. Brandon then asked the tool to write the three bodies ("we just want a
  working end-to-end demo-able POC"). Recorded here, in `docs/KNOWN_GAPS.md` and in ADR-0006. The
  trait `DependsOn=HandWritten`, the Playwright title prefix `[hand-written]` and the
  `--no-hand-written` flags of `test.sh` and `scripts/audit.sh` were removed in the same change:
  M1 and M3 were the only milestones with hand-written zones, so nothing would use them again.
- **M4 was built by three parallel lanes from one brief** (Api with the tool layer, evals and
  replay; the MCP server and scripts; the web work in a throwaway worktree), then integrated,
  reviewed by four reviewers and one verifier, and gated. Every commit of the lanes was written by
  the tool and carries the repository's co-author trailer.
- **The "no submit tool" ADR is 0008, not 0005.** The plan numbered it 0005; that number went to
  preview mode in M1P, so the next free number is used.

## .NET build

- **`.slnx` solution file.** The XML solution format is the .NET 10 default and diffs cleanly.
- **`AnalysisLevel` latest, warnings as errors, XML docs required on every public member.** Test
  projects suppress CS1591 only, because test names are the documentation.
- **xunit.v3 on Microsoft.Testing.Platform, selected in `global.json`.** The .NET 10 SDK no longer
  runs xunit.v3 through VSTest. `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` and
  `coverlet.collector` were dropped because they are VSTest-only; a coverage package for the new
  runner needs Brandon's approval (see the M0 gate summary).
- **EF Core migrations are generated code.** `src/Api/Data/Migrations/.editorconfig` marks them
  `generated_code = true` so style rules do not fail the build on files nobody hand-edits.
- **`Edi` and `Edi.Tests` projects are created in M3**, not as empty placeholders in M0.
- **`McpServer` registered no tools until M4.** From M0 to M3 it hosted the stdio transport so the
  solution layout was complete; M4 gave it the seven storefront tools ("Agent (M4)" below).
- **Protocol identifiers appear in code.** Program, transaction and field names the ERP mock must
  speak are protocol, not branding; vendor names stay in docs with the "modeled on; not affiliated"
  phrasing.

## Domain

- **The handler chain has no dependency-injection reference.** `HandlerChainBuilder.Build` takes
  `IEnumerable<IHandler<TParameter, TResult>>`; the Api resolves that sequence from DI and hands it
  over, which is how "resolves every handler from DI" is satisfied without the Domain referencing
  `Microsoft.Extensions.DependencyInjection`. ADR-0003.
- **Transient handlers, a fresh chain per request.** Handlers are stateless; the parameter and
  result carry everything, so no chain is ever shared between requests.
- **Order handler numbers:** `ValidateCart` 500, `RepriceFromErp` 600,
  `Extensions/RequireJobNameForLakeside` 650, `ApplyPoRules` 700, `PersistOrder` 800,
  `EnqueueOutbox` 900. Gaps of one hundred leave room for extensions.
- **The configurator reports everything at once.** Derived values, bill of materials and adders
  are computed even when there are violations, and `valid` is false; the UI shows the whole
  picture instead of hiding it behind the first error.
- **Unknown option ids or values are violations, not exceptions.** Rule id `OPTION`; a client
  bug becomes a readable message rather than a 500.
- **One rules table in `docs/CONFIGURATOR_RULES.md`** holds options, constants, rules, bill of
  materials and the price composition; the gate requires the constants to be listed in one place.
- **Prices round half to even at two decimals.** Quantity breaks are expressed in base units; a
  PK or CT price is the base unit price times the unit factor.
- **Web order numbers are `W-` plus six digits**, sequential per database, so they sort and read
  well in a demo and fit the ERP's 20-wide `CUOR` field.
- **AD-WIDTH adds only for the 34-inch slab.** The brief first said 36 adds 25.00, but 36 is the
  default and the default door must carry zero adders; the builder resolved it the consistent way.
- **64 products, not about 40.** The 34 bill-of-materials SKUs (16 slabs and 18 kits) are sellable
  accessories, so the catalog is larger than the specification's estimate (61 until M4 added the
  three agent-story products). Stock doors use the
  `DR-` prefix so every id fits the ERP's 15-character item field.

## Api

- **Minimal APIs, not controllers.** ADR-0001.
- **EF entities are separate from Domain records.** Domain records are immutable positional
  records; the entities in `src/Api/Data/Entities` are the persistence shape, and the seeder maps
  one to the other.
- **`DATABASE_PATH` names the SQLite file.** `dev.sh` points it at `.run/northwoods.db`; unset,
  the Api writes `northwoods.db` into its content root. Tests use a temp file per fixture.
- **Startup migrates, then seeds only when the database is empty.** Reset is the explicit way to
  return to seed, so a restart never discards demo state by surprise.
- **Reset wipes and reseeds in one transaction and reports row counts.** Measured at 181 ms;
  the gate allows 5 s.
- **Sessions are in memory, last twelve hours and survive a reset.** Sessions are not seed data,
  and signing the ops user out while they click Reset would be hostile. They do not survive a
  restart, which is fine for a demo.
- **Anti-forgery is a double-submit cookie, no token route.** Every response issues a readable
  `XSRF-TOKEN` cookie when the request had none; state-changing `/api` calls must echo it in
  `X-XSRF-TOKEN` or get 400. Requests carrying an `Authorization` header skip the check and never
  fall back to the cookie, because browsers cannot attach that header cross-site without a
  preflight.
- **One authentication scheme covers the bearer token and the cookie.** The admin bearer token
  acts as the seeded ops user; dealer-scoped tokens, HMAC-derived from the admin token, arrived
  with the MCP server in M4 ("Agent (M4)" below).
- **`GET /api/v1/sessions/options` was added for the picker.** The specification lists the
  sign-in routes but not where the picker gets its entries.
- **`GET /api/v1/sessions/current` answers 401 when signed out**, matching "401 when
  unauthenticated"; the web app maps that to a null session.
- **Problem details carry the W3C trace id.** `traceId` is the 32-hex trace id of the request's
  `Activity`, which follows an incoming `traceparent`, so the ops log and the UI correlate.
- **JSON console logs plus a plain-text startup banner.** Logs are JSON for the integration log
  story; the admin token and database path are printed as plain lines so `dev.sh` and a human can
  read them.
- **Same-origin through the Vite proxy, no CORS.** The dev server proxies `/api` and `/health` to
  the Api, so cookies are first-party and no CORS policy is needed.
- **Unpriced line while the ERP is down keeps the specification's 503.** Brandon on 2026-12-10:
  this is a demo-only POC, no special handling for an ERP outage beyond what the spec states.

- **Catalog, prices and stock come from the Domain seed; the Api holds only the catalog.** The
  Api copies products and units into SQLite at seed time. Contract prices and availability live in
  MockErp (which references the Domain seed) and reach the Api over `IErpClient`, so the ERP stays
  the price owner and the Api keeps only a price cache.
- **`IErpClient` has one implementation, `MiErpClient`, over a typed `HttpClient` with the standard
  resilience pipeline.** Integration tests point its primary handler at the MockErp test server, so
  the full Api-to-ERP path runs in-process.
- **Pricing `source` is `live` or `stale` in M1.** A successful ERP call is `live` and refreshes
  the price cache; a failed call serves the last cached price as `stale`; no cache means 503.
  `cache` appears with M2's short TTL cache. ADR-0004.
- **Staged dispatcher rule.** The submit chain ends with `EnqueueOutbox`; in M1 the request then
  dispatches that outbox entry inline (`AddBatchHead`, `AddBatchLine` per line, `Confirm`) and
  answers 202 with the ERP order number, because the specification calls M1 "synchronous to ERP
  for now". M2 moves dispatch to a background service without changing the chain. ADR-0002.
- **`Idempotency-Key` is required from M1.** Same key and same customer return the original
  order with 202 and the cart untouched; a missing or malformed key is 400. Cheap now, essential
  once dispatch is asynchronous.
- **Anonymous read of inventory and configurator validation; prices only when signed in.**
  Availability and rule evaluation are not customer-scoped, so a signed-out visitor can explore a
  door; the `price` block appears only for a signed-in buyer, which is the `storefrontAccess` rule.
- **Cart lines merge by product and unit.** Adding a plain line that matches an existing one adds
  the quantities; configured lines never merge, since two doors with the same base SKU can differ.
- **ERP-sourced widgets carry an "ERP: simulated" tag.** The storefront pages are Real in full
  mode (the preview flips some, see the M1P section); the tag says the number behind a price, an
  availability figure or an ERP order number came from the stand-in, which keeps the
  real-simulated-concept rule honest at the widget level.
- **Reset succeeds even when the ERP mock is unreachable.** The local reseed is already
  committed by then; the Api logs a warning instead of failing a demo reset over a mock that is down.
- **Resilience values for the ERP client:** attempt timeout 3 s, total 10 s, two retries with a
  300 ms base delay. Demo-sized, so an outage shows up in seconds; the defaults would stall a page
  for half a minute.
- **The ERP token provider is a singleton over a named `HttpClient`.** It caches the token until
  60 s before expiry; a 401 invalidates it and retries once, a second 401 is "ERP unavailable".
- **A request stops calling the ERP after its first failure** and answers the rest of its lines
  from the cache, so a down ERP costs one retry cycle per request, not one per line.
- **Configured line price = ERP unit price of the base product for the line's unit and quantity
  plus the adder total**; extended price rounds half to even. The cart and `RepriceFromErp` share
  that rule.
- **Unknown product on `POST /carts/current/cartlines` is 404**, as the contract lists; bad unit,
  quantity or configuration is 400. Pricing and inventory treat an unknown product as 400 because
  they take a list.
- **Configurator validate never answers 503.** A signed-in buyer gets a stale price from the cache
  or no price block at all; the rule table still renders. The contract was corrected to match.
- **Order numbers come from the autoincrement identity** (`W-` plus the id, six digits), set in
  the same transaction as the insert; reset clears `sqlite_sequence` so `W-000001` and `CO000001`
  restart together after a demo reset.
- **Checks on `POST /orders` run in this order:** 401, 403 for a session without a customer,
  `Idempotency-Key` shape, existing (customer, key) pair returns the original 202, body
  validation, empty cart, then the chain. A concurrent duplicate-key insert is also answered with
  the original order.
- **Order timeline steps:** `Queued`, `AddBatchHead`, `AddBatchLine` per line, `Confirm`;
  `DispatchPending` when the ERP is unavailable; `DeadLettered` on an ERP business rejection. Each
  event stores the request's trace id.
- **A dispatch that finds `ConfirmSent` already true does not send `Confirm` again.** The outcome
  of the earlier `Confirm` is unknown, so the row stays pending with an event saying so; M2's
  `MockLstBatchHeadByRef` recovery resolves it.
- **Cache rows are upserted with a tolerated first conflict.** Two concurrent requests for the
  same uncached price or stock level both try to insert the row; the loser catches the unique-index
  `DbUpdateException`, detaches its entity and updates the winner's row instead. The cache is an
  optimisation, so the last writer wins. EF Core's `SaveChangesFailed` log event is ignored for
  this context because the conflict is handled where it happens; the Api exception handler still
  logs anything that escapes.

## MockErp

- **Credentials come from the environment or are generated and printed.** `dev.sh` writes them to
  the git-ignored `.run/secrets.env` (mode 600) and passes them to both services, so nothing
  secret is ever committed and a manual `dotnet run` still works.
- **Wrong user password is `invalid_grant` with 400; wrong client secret is `invalid_client`
  with 401.** RFC 6749 §5.2 distinguishes the two, and the contract was written to match.

- **Business errors arrive with HTTP 200 inside the envelope.** `results[].errorCode`,
  `errorMessage` and `errorField` carry them, as the MI envelope documents; HTTP 401 and 404 are
  reserved for a bad token and an unknown program or transaction.
- **Customer numbers equal the demo customer ids** (`HOMETOWN`, `LAKESIDE`, `BIGBOX`); one
  identifier across Api, ERP mock and EDI keeps the demo readable.
- **Batch numbers are `B` plus six digits, customer order numbers `CO` plus six digits**, with
  mock statuses `05` open, `22` confirmed, `66` shipped; the public pages document the field names,
  not the values (see `docs/PLATFORM_NOTES.md`).
- **Programs are registered by name.** The execute route resolves a program from a registry, so
  `MockPricingMI` and `MockInventoryMI` were added without touching `OIS100MI`.
- **`POST /_reset` clears batches and orders and keeps tokens valid**, so the Api's reset can call
  it without re-authenticating.
- **`CONO` is echoed on every successful record**, the supplied value or `1`, so a client that
  reads the company back finds it where an MI record would carry it.
- **Malformed numeric inputs are `MISSING_FIELD` naming the field.** The envelope has one error
  shape and the modeled platform publishes no code list, so a quantity that is not a whole number
  or a negative price is reported the same way as an absent mandatory field, with a message that
  says what is allowed.
- **`MockLstPriceBreak` converts base-unit breaks to the requested unit**: minimum quantity is
  the ceiling of the base quantity divided by the unit factor; the price is the break price times
  the factor, rounded half to even.

## Web

- **Browser router in full mode.** The Vite dev server has SPA fallback. The GitHub Pages preview
  (M1P) decides its own router and service worker.
- **Demo-class convention.** Every `src/pages/*Page.tsx` exports `demoClass` (`real`,
  `simulated`, `concept`); the router passes it through the route handle and the layout renders the
  "Simulated" badge or the "Concept: not implemented" ribbon. `scripts/audit.sh` check 6 enforces
  the export and the label strings, which is how "every simulated or concept screen carries its
  label" becomes mechanical.
- **TypeScript 6 with a peer override for `openapi-typescript`.** The Vite template ships
  TypeScript 6; `openapi-typescript` 7.13 still declares a 5.x peer. `package.json` overrides the
  peer to the installed TypeScript instead of downgrading or using `--legacy-peer-deps`. Drop the
  override when the generator supports TypeScript 6.
- **Generated API types are committed and checked in CI.** `npm run generate:api` followed by
  `git diff --exit-code` keeps `src/api/schema.d.ts` in step with the contract.

- **Search and validation calls are debounced at 250 ms.** Fast enough to feel live, slow enough
  not to flood the Api while typing or clicking through options.
- **One `Idempotency-Key` per submit attempt**, generated with `crypto.randomUUID()`, reused when
  the request fails before a response arrives and replaced after an error response, so a retry
  after a dropped connection cannot create a second order.
- **The door preview is pure SVG from the selections.** It never waits for the validate call, so
  the picture moves with every click even while the Api is slow.
- **Ops sessions cannot buy.** A session without a customer (the ops user) sees the catalog like a
  visitor: no prices, no cart, no orders, and the sign-in prompt names the reason.
- **Configurator validation is an RTK Query query, not a mutation**, tagged with `Session`, so the
  price block appears and disappears with sign-in without the page re-posting by hand.
- **Add-to-cart waits for the debounced quantity.** The button is disabled while the typed and
  priced quantities differ, and the "Added to your cart" status clears on the next change, so what
  the user sees priced is what gets added.

## Scripts and audit

- **`dev.sh` builds once, then runs both services with `--no-build`.** A cold start measured at
  13.3 s on the development laptop; the gate allows 60 s.
- **Banned-terms check fails closed.** A missing or empty `docs/private/banned-terms.txt` fails the
  audit with a message to Brandon; `BANNED_TERMS_FILE` overrides the path. An audit that passes
  with no terms would be meaningless.
- **Work-marker check excludes `docs/KNOWN_GAPS.md` and `CLAUDE.md`.** CLAUDE.md quotes the words
  it bans; the audit script itself builds the pattern from fragments so it never matches itself.
- **Working-tree secret scan allowlists `.run/` and `.claude/worktrees/`.** Both are git-ignored;
  the first holds the generated demo credentials on purpose. The history scan has no allowlist.
- **`demo-reset.sh` distinguishes unreachable, rejected token and other failures by HTTP status.**

- **Playwright lives in `tests/e2e` as its own npm project.** The specification's layout puts
  the browser tests beside the other test projects, not inside `web/`. `setup.sh` installs the
  Playwright Chromium build (the one network step); `E2E_BROWSER_CHANNEL=chrome` runs the suite
  on the machine's installed Chrome instead, which is how the suite runs without a browser download.

## Preview (M1P)

The contract is `docs/PREVIEW_MODE.md`; the reasoning is ADR-0005.

- **Backend seam as a `baseQuery` swap.** One `Backend.request(method, path, body)` interface,
  chosen at build time by `VITE_BACKEND`; pages and generated types are untouched. Simplest place
  that covers every call and keeps the `http` behaviour byte-for-byte.
- **Hash router only in preview.** Pages has no rewrite rule; full mode keeps the browser router so
  its URLs stay clean.
- **Base path defaults to `/`; Pages sets `/<repository-name>/`.** The workflow derives it from
  `github.event.repository.name`, so a rename or fork needs no edit.
- **Price `source` value is `simulated`.** Added to the storefront contract in v0.3.0 and approved
  by Brandon on 2026-12-10; one constant on each side.
- **Order numbers are `P-000001` and up, kept per browser.** The `P-` prefix cannot be mistaken
  for a `W-` order that reached the ERP mock.
- **Simulated submission scope.** The preview validates PO (1 to 20 characters), job name (at most
  30) and notes (at most 500), stores the order and writes one `Simulated` timeline event. The
  handler chain and the LAKESIDE extension run only in full mode.
- **Service worker strategy.** Hand-written; precache the shell, seed and assets; cache-first for
  same-origin `GET`; navigations fall back to the cached `index.html`; `_framework/*` cached on
  first use; `.br` and `.gz` twins are not precached. Cache lookups ignore `Vary`: the offline
  spec found on 2026-12-10 that `vite preview` answers `Vary: Origin`, and with `Vary` honoured the
  `crossorigin` script and stylesheet requests missed the entries `cache.addAll` had stored, so the
  shell rendered blank offline while the navigation and favicon were served.
- **The runtime loads on the first call into the rules, not per page.** The signed-in catalog
  prices its page through `PriceLines`, so that visit loads `_framework/*` once and the service
  worker keeps it. Browsing signed out and opening the cart never load it. Re-implementing contract
  prices in TypeScript to keep the catalog runtime-free would duplicate a rule; the deviation from
  the planned check is in `docs/KNOWN_GAPS.md`, and Brandon confirmed it on 2026-12-11.
- **`Domain.Wasm` suppresses IL2026 and IL3050 with the reason in the project file.** The trimming
  and AOT analyzers warn on every `JsonSerializer` call; both exports go through the
  source-generated `PreviewJsonContext`, and `scripts/publish-wasm.sh` output is checked by calling
  both exports from a JavaScript host, so the warnings are suppressed beside that justification.
- **`Backend.request` takes an optional headers map as its fourth argument.** Its one use is
  `Idempotency-Key` on order submission; the seam stays a plain function instead of growing a
  request object.
- **The entry-door schema is copied to TypeScript, guarded by a drift test.** The runtime exports
  only validation and pricing, so `GET configurator/{model}/schema` is served from
  `web/src/backend/local/entryDoorSchema.ts`, and the configurator form renders before the runtime
  is fetched. `entryDoorSchema.test.ts` parses `EntryDoorOptions.cs` and `EntryDoorRules.cs` and
  fails when the copy drifts.
- **Screen classes flip to Simulated in preview through the router, not the pages.**
  `simulatedInPreview(class, isPreview)` wraps the `demoClass` of the home, sign-in, cart, orders
  and order routes, so one place decides which Real screens are Simulated in preview.
- **Prettier ignores `web/public/_framework/`.** The published runtime is copied there by
  `scripts/publish-wasm.sh` and is git-ignored; without the ignore, `format:check` fails on any
  machine that has built the preview.
- **A configured cart line goes back through the rules when its quantity changes.** The configured
  price depends on the quantity through the base product's breaks, and the Api reprices every line
  on every read; the preview reprices on the change. Unconfigured lines keep picking a stored
  break without the runtime.
- **Home and Cart are Simulated screens in preview.** The home page's health card answers for an
  Api and database that do not exist there, and the cart page hosts the simulated checkout, so
  both flip through `simulatedInPreview` like sign-in and orders.
- **The service worker precaches with `cache: 'reload'` and never lets a failed `cache.put` fail
  a request.** Without `reload`, a browser that held the previous deploy's `index.html` in its
  HTTP cache would store it under the new version's cache name; a `put` that fails on quota or a
  partial response must not turn a 200 into a network error.
- **Parity fixture normalization.** Comparison drops `price.asOf` and `price.source` only; every
  other field must be equal, in the Api test, the Domain test and the browser test.
- **Lighthouse is run by hand** against the published URL, and the scores are recorded in the
  walkthrough; the tool does not run it.
- **The QR code dependency (`qrcode`, dev only) was approved on 2026-12-10.** `npm --prefix web run
  qr` writes `docs/preview-qr.svg`.
- **The footer commit hash comes from the workflow, not a manual dispatch.** `VITE_COMMIT` is the
  first seven characters of `github.sha` on every deploy; this replaces the kickoff note that it
  would be written by a manual workflow dispatch.
- **Pages deploys on push to `main` touching `web/`, `src/Domain/`, `src/Edi/` or
  `src/Domain.Wasm/`, and on manual dispatch.** The Pages trio of actions is pinned to the
  versions in `docs/PLATFORM_NOTES.md` row 11.
- **The `preview` CI job builds with the Pages base path** so the preview tests run against the
  same URL shape that is published.
- **Preview specs use hash routes** (`#/cart`) resolved against the base URL, and a preview-only
  support module; the full-mode helpers are not changed.
- **Pages was enabled with the GitHub Actions source through the API, on Brandon's approval**
  (2026-12-11). The first `pages.yml` run failed at `configure-pages` because the site did not
  exist yet; the workflow keeps `enablement` off, so a run never changes a repository setting by
  itself.
- **The phone check is one spec in a second Playwright project.** `order-flow.spec.ts` runs again
  under the Pixel 7 profile; the other specs stay at the desktop size, so the preview job grows by
  one test instead of doubling.

## Decided at kickoff for later milestones

Recorded from the kickoff review on 2026-12-10 so they are not re-decided; each gets its full
entry when its milestone starts.

- Seed JSON in `src/Domain/Seed` is the single source of demo data for the Api and the preview.
- `Domain.Wasm` stays outside the default solution build until M1P.
- Preview mode (M1P): hand-written service worker, hash router, footer commit hash written by a
  manual workflow dispatch, Lighthouse run by hand, twenty shared test configurations compared
  between preview and Api.
- Order dispatch (M1 onward): `Idempotency-Key` required from M1, status enum
  `Queued`, `Submitted`, `Shipped`, `Invoiced`, `DeadLettered`, staged dispatcher rule, per-line
  point-of-no-return recording with a `ConfirmSent` step, one-shot `timeoutAfterCommit` chaos,
  lost-`AddBatchHead` recovery through `MockLstBatchHeadByRef`, retry allow-list keyed by
  transaction name.
- MockErp (M2): `_orders` returns batch heads and confirmed orders separately.
- Handler chain (M1): transient handlers, a fresh chain per call.
- Short tiers get an "M5-lite" polish pass instead of the full M5.

## Hardening (M2)

Defaults chosen where the brief left room; each is the simplest honest option.

- Control routes `/health`, `/_chaos` and `/_reset` on the mock are exempt from chaos, so chaos can always be cleared when a token exists. The error rate applies to `/M3` calls only.
- `timeoutAfterCommit` is one-shot and consumed only when Confirm succeeded, so the order exists when the 504 is sent.
- The mock aborts the request when a latency wait is cancelled; the in-process test server otherwise answers an empty 200.
- Reads: 800 ms total, 350 ms per attempt, two retries (three attempts, as `ErpRetryTests` already expected), exponential backoff from 50 ms with jitter, breaker at 50 percent over 10 s with at least 4 calls, open 5 s.
- Writes: 3 s per attempt, 10 s total, never retried by the HTTP layer; the dispatcher owns write retries.
- Price key is customer, ship-to, warehouse, product, UOM, currency, quantity; currency is the constant USD. A null ship-to means the customer's default. Cache TTL is `Pricing:CacheTtlSeconds`, default 30.
- Order of answers: fresh cache, live, stale cache. Old price rows are deleted by the migration because they lack ship-to and warehouse.
- Reset warms HOMETOWN and LAKESIDE at quantity 1 in the base UOM plus all availability, in one transaction with logging suppressed, then deletes the log again.
- SQLite runs in WAL mode because the dispatcher and the log write concurrently.
- Outbox defaults: poll 500 ms, 5 attempts, backoff 2 s doubling to 30 s with plus or minus 20 percent jitter, stale lock 60 s. Only unavailable failures count as attempts; a business error dead-letters at once.
- The dispatcher claims a row with a conditional update on the status and the last attempt time it read, so two hosts that both see a stale `Dispatching` row cannot both take it; it runs one row per scope. The retry route resets a row with the same conditional update, in one transaction with the order's return to `Queued`, and answers 409 when the row changed under it; without the transaction the dispatcher could deliver the row before the order's status was saved and the stale `Queued` write then won (seen once in the full audit).
- A dispatch cancelled by a stopping host puts the row back to `Pending` with its recorded progress before the cancellation propagates; the stale lock remains the recovery for a host that dies without stopping.
- The dispatcher loop survives any exception that is not its own stop signal: it logs and waits one poll interval, since a worker that dies silently is worse than one that retries.
- Pre-fix mode restarts from `AddBatchHead` whenever a row has recorded progress, so a manual retry of a dead letter repeats the defect too; only a first delivery is clean.
- A cancelled ERP attempt is logged as `timeout` whatever cancelled it: inside the pipeline the attempt timeout and a caller's cancellation are the same token, and a cancelled read of the answer body is logged the same way.
- Error alerts in the storefront show a trace id only when the problem body carries one. The brief's fallback to the last header sent was dropped: with polling, that id belongs to another request.
- Resume: look up by reference before creating a batch, adopt lines by `CUOR` equal to `<web order>/<line>`, read the batch status before repeating Confirm (status 22 adopts `MockConfirmedOrno`). Pre-fix mode (`Demo:NaiveRetry`) skips all of it, to reproduce RCA-001.
- Retry route answers 409 for a Done row and for a Dispatching row that is not stale; 404 for an unknown id.
- The integration log uses its own short-lived context, swallows its own failures, uses a random trace id without an Activity, and caps detail at 500 characters.
- The migration turns `ConfirmSent` into a `Step` column and copies the batch number onto the row.
- Test host only: `FailAfterErpCalls`, `LoseResponseOfErpCall`, `WithSettings`, and `ErpDown=false` also closes the breakers.

## EDI (M3)

Defaults for the EDI lane, chosen before the build so the three lanes agreed; each is the simplest
honest option. The playground and the inbox run the same C#.

- Delimiters always come from the ISA inbound and from the partner profile outbound; `Delimiters.Default` is the only place `*`, `>` and `~` are spelled out in code.
- Envelope validation returns a result and never throws; only an unreadable ISA (`EdiFormatException`) stops the pipeline, and then there is no 997 because the ids a 997 needs were not readable. The document is `Rejected` with the reader's message.
- Rejections carry X12 codes: AK502 `1` to `5` on the transaction set, AK905 `1` to `6` on the group; interchange problems (ISA13 vs IEA02, IEA01 count, sender or receiver not the profile's) reject the group with AK905 `6` and the detail in the message. A missing required segment rejects with AK502 `5` plus an AK3 note; an unknown segment is accepted with errors (`E`), not rejected.
- 855 line statuses are `IA` accepted, `IP` price changed, `IQ` quantity changed, `IR` rejected; BAK02 is `AD` when every line is accepted as ordered, `AC` with changes, `RJ` when nothing is accepted. A rejected line's reason travels in `REF*ZZ` after its ACK.
- The cross-reference is keyed on the buyer's part number (`PO1` qualifier `BP`); the vendor part is informational.
- Units: the PO unit is looked up exactly (after trimming) in the profile's `unitOfMeasureMap`; a string value renames the unit (factor 1), an object `{ "uom", "factor" }` converts it (quantity x factor, price / factor rounded to 4 decimals, reported as `IQ`); an unmapped unit stands as written. The resolved unit must be one the product sells, otherwise the line is rejected (`IR`, "unit of measure 'X' not sold"). Nothing is guessed from prices: a first draft converted to whichever unit's contract price was nearest the PO price, and that could change a quantity silently, so it was removed.
- Price variance is measured against the seeded contract price book (the same data the ERP mock prices from) in the resolved unit and quantity; within tolerance the line is accepted and still recorded as a variance row, at the PO price or, since ADR-0009, at the contract price as the profile's `withinTolerancePrice` says; beyond tolerance the profile's action applies (`accept-at-contract` gives `IP` at the contract price, `reject-line` gives `IR`, `hold` holds the whole document with no order and no 855). Dollar impact is `(PO price - contract) x quantity`, signed. The order chain still reprices live through the ERP as for any order.
- A duplicate PO (same partner, same BEG03, an order or a held document already exists) creates nothing and is acknowledged with an 855 `RJ` so the partner learns of it; the playground never runs the duplicate check because it is stateless.
- EDI orders go through the one chain by way of the partner customer's database cart, so `PersistOrder`'s cart check and cart emptying stay untouched; the idempotency key is `edi:{partner}:{po}:{ISA13}` and the user is the marker `edi@{partner}.partner`.
- A missing `N1*ST` means the customer's default ship-to; an unknown location code fails the document (`RJ`), it does not guess.
- Outbound control numbers are per partner and kind (`ISA`, `GS`, `ST`), start at 1 and advance in the transaction that stores the document; SSCC serials are per partner and start at 1. Writers emit one segment per line; the reader tolerates it.
- The 856 spreads order lines over packs round-robin and carries one SSCC-18 per pack in `MAN*GM`; the 810 states terms from the profile and its `TDS` total is in cents.
- Ship and invoice events update every order (`Shipped`, `Invoiced` with timeline steps); only EDI orders get an 856 and an 810. An invoice before a shipment is 409; a repeated event is applied once.
- The mock ships first and posts both events; when the Api does not accept them the mock un-ships and answers 502 so the console button can be pressed again. The ship route goes through the chaos faults like the execute endpoint; the control routes stay the three from M2.
- The internal events route authenticates with the startup shared secret `ERP_EVENTS_SECRET` in a header; without one configured the route answers 401 and the Api logs a warning at startup.
- `EDI_ROOT` defaults to `<repo root>/edi`, found by walking up from the content root to `DealerQuoteToOrder.slnx`. The inbox is polled (default 1 s), one file at a time, skipping a file whose size is still changing; processed files move to `processed/`, failed ones to `failed/`.
- `edi certify <partner>` runs in the Api process with a temporary database, no dispatcher and no watcher, needs the ERP mock up (it reprices live like every order) and loads `.run/secrets.env` when the environment has no ERP credentials; exit code 2 means "start ./dev.sh". Its expectations derive from the profile so a second partner with another variance action passes without a code change.
- The `/api/v1/edi/*` routes (partners, fixtures, playground) need the ops role in full mode because an 855 shows a partner's contract prices; the preview has no roles.
- Preview parity for the playground is proven through the committed golden acknowledgments: the Api test and the preview browser test both compare to the same files after normalising dates and control numbers.
- The variance report endpoint runs `reports/edi_price_variance.sql` as written and maps its columns by name, so an analyst can change the query without a build. The running sum uses a `ROWS` frame so lines received in the same instant accumulate one by one.
- A functional group with accepted and rejected sets is `AK9*P`; an interchange without a GS gets `AK1*PO*0` and `AK9*R*0*0*0*6`; an unknown segment is accepted with errors (AK502 `5` plus an AK3 whose AK304 is `1`); no AK4 is ever written.
- Only the first accepted 850 of an interchange is mapped and ordered; later sets in the same interchange are acknowledged in the 997 but not ordered (`docs/KNOWN_GAPS.md`).
- Writers replace a delimiter character or line break inside a value with a space, so a description can never break an envelope.
- Inside the library an `InboundResult` writes its acknowledgments with the caller's one `ControlNumbers` and no BAK08; the Api rewrites the 997 and the 855 with allocated numbers before storing them. The `duplicate-po.855.edi` golden is therefore the stateless `AD` output, the duplicate check being the Api's. BAK04 is the acknowledgment date.
- Inbound document statuses: `Received` while processing, then `Ordered`, `Held`, `Duplicate`, `Rejected` (no line survived mapping, or the file could not be read) or `Failed` (unknown ship-to, PO number over 20 characters, chain error, ERP down). Outbound documents are `Sent` once their file is written. Variance rows are recorded for `Ordered`, `Held` and `Rejected` documents, not for duplicates or failures.
- The 856 spreads the shipment's pack weights evenly (one average per pack) because the mock reports weights per pack and the writer has one TD1 per shipment. Certification 850s carry no `N1*ST` and so use the partner customer's default ship-to.
- `Edi.Tests` references `Domain` for `SeedContractPrices`, so the golden acknowledgments are computed from the same price book the Api and the ERP mock use.
- At stop one the tests that needed a hand-written zone carried the xunit trait `DependsOn=HandWritten` or the Playwright title prefix `[hand-written]`, and `./test.sh --no-hand-written` and `scripts/audit.sh --no-hand-written` left them out so the rest of the suite could gate a commit. All of it was removed when the waiver made the zones ordinary code (process section above).

Settled after the M3 review (26 findings raised by five reviewers, 20 confirmed by the skeptics):

- An 850 whose BEG01 is not `00` (original) is acknowledged `RJ` on every line with the purpose code in the reason and never ordered; cancellations, changes and replacements are outside the POC and the partner learns so from the 855.
- `ReadDelimiters` enforces the ISA's fixed width: the 16 element separators must sit at their fixed positions and ISA13 must be nine digits, otherwise the file is `Rejected` as unreadable instead of being split on the wrong characters.
- A profile's qualifiers are two characters, its ids may not contain its delimiters and its delimiters may not be letters, digits or spaces, so an outbound ISA is always 106 characters wide.
- The tolerance is compared on the exact percentage; the two-decimal rounding is for display and storage. A line whose converted quantity would not fit an `int` is rejected as "quantity too large".
- The duplicate check also counts an inbound document that links an order and any EDI order of the customer with the same PO; a failure after the chain committed marks the 850 `Failed` with the order linked and the partner set on the order, so the missing acknowledgment is visible and a resend is a duplicate, not a second order.
- A repeated ship or invoice event rewrites an outbox file that is missing, so a file write that failed after the commit heals on the mock's retry.
- `edi certify` copies the partner profiles and fixtures into a temporary EDI root, so its acknowledgments never land in the real outbox with control numbers that restart at one; its orders stay in the temporary database because the dispatcher is off.
- The mock rolls a shipment back only when the Api refused the `shipped` event; when `shipped` was accepted and `invoiced` was not, the shipment stands, the call answers 502 and the next ship call resends only the invoice event. `Unship` gives an invoice number back only while it is the latest one, so a concurrent ship never shares a number.
- The inbox watcher skips a file it has handled but could not move until the file disappears, instead of reading it again on every poll.
- An invoice event in another currency than the order's is a 400 validation problem; the order's currency is the invoice's.
- The inbox drop writes to a unique `.part` name and answers 409 when the target name exists at the moment of the move.


## Agent (M4)

Defaults for the agent lane, chosen before the build so the three lanes agreed; each is the simplest
honest option. The threat model is `docs/AGENT_SAFETY.md`; the decision not to give agents a submit
tool is ADR-0008.

- Seven tools, six read-only and one consequential (`set_cart_lines`); no submit tool (ADR-0008). The MCP tool names are the specification's; the three WebMCP tools carry a `northwoods_` prefix because the page shares the browser's tool namespace with other sites.
- The routes under `/api/v1/agent` mirror the tools one to one and answer the shapes the storefront already uses (`Cart`, `Order`, `PricingResponse`, `InventoryResponse`), so a client built for the storefront reads them unchanged; `GET /api/v1/agent/status` is the one route that needs no customer scope, so the page can learn the state without a tool call.
- The channel comes from `X-Agent-Channel` (`mcp`, `webmcp`, `api`); `replay` is reserved for the server-side runner and cannot be claimed over HTTP; an unknown value is recorded as `api`.
- Kill switch: `StorefrontSettingsEntity.AgentToolsEnabled` (seed `agentToolsEnabled: true`), read on every call. Off answers 503 with the problem type `agent-tools-disabled`: the operator made the service unavailable, which is not about the caller's identity or a missing resource. The WebMCP flag is the existing `EnableWebMcpTools` column; `PUT /api/v1/ops/agent/settings` flips either and refuses a body with neither.
- Customer scope comes from the principal's `customer_id` claim, never from an argument; no scope (the ops user, the admin token) is 403 `denied`; another customer's order is 403, not 404, and audited `denied`, so a probe is visible and the detail names no data.
- Rate limit: an in-memory sliding window of 60 s per customer and user (`Agent:RateLimitPerMinute`, default 60), `TimeProvider` based, reset by the demo reset; 429 with the limit and the seconds to wait in the detail.
- Caps: `Agent:MaxLineQuantity` (500) is judged on the quantity a line would end with, so add 40 then add 11 under a cap of 50 is refused; `Agent:MaxCartLines` (25) is judged on the resulting line count, only when the request adds a line, and attributed to the last add. `set_cart_lines` validates the whole request against a simulated cart before writing anything; changes are keyed by product and unit because the cart already merges those; configurable products are refused for every action; an update or remove of a missing line is a 400 naming the change.
- Audit: one `AgentAudit` row per call, written in its own scope after the call (also on exceptions, cancellations and ERP outages), arguments as sent and cut at 2,000 characters, cleared by reset (`counts.agentAudit`). A body the framework cannot parse never reaches the tool layer and leaves no row (`docs/KNOWN_GAPS.md`).
- Agent-prepared mark: `CartEntity.AgentPreparedAt`, set by `set_cart_lines`, cleared by any manual cart save, by submit and by reset; a submitted marked cart gives `Source = Agent`. `Cart.agentPrepared` is required in the contract because the Api always sends it.
- Dealer tokens: the lowercase hex of HMAC-SHA256 with the admin token's UTF-8 bytes as the key and the customer id's as the message; derived on request, never stored; `DealerTokens` is a singleton over `AdminToken`. The handler tries the admin token first and then matches the presented token in constant time against every customer; the principal is the customer's first buyer by email with `auth_method: bearer` and `token_scope: agent`, and `DealerTokenScopeMiddleware` answers 403 outside `/api/v1/agent`. Listed by `GET /api/v1/ops/agent/tokens`; `dev.sh` prints them from that route to the terminal; the Api's banner does not print them. BigBox has no buyer user, so its token is listed and answers 401.
- `search_products`: every whitespace-separated word (at most 6; the query at most 80 characters) must match the id, name, category or description with a parameterised, escaped `LIKE`; results are ordered by how many words the name contains, then name, then id. The storefront's `GET /products` keeps its single-substring search.
- `get_price_and_availability` returns inventory once per distinct product; an ERP business rejection on inventory is a 400 under `lines`. `list_recent_orders` sorts in memory by `SubmittedAt` and then id (SQLite cannot order `DateTimeOffset`), so the history order (id `-1`) sorts last among equals.
- Seed: three stocked products (the catalog goes from 61 to 64; the five pinned counts, the catalog's last-page count, the pre-warmed price cache 122 to 128 and inventory cache 61 to 64 were updated) and one seeded Hometown order `W-000990` with the explicit id `-1`, inserted by the seeder and therefore by every reset, so the first live order is still `W-000001` and reset counts `orders: 1`, `lines: 3`, `events: 4`. The ERP mock has no record of it: it is history.
- Evals: ten authored transcripts in `evals/tasks/*.json` (the file name is the id, checked at startup; `EVALS_ROOT` points elsewhere). `EvalRunner` empties the task customer's cart and resets the limiter before each task and does not clear the audit log. The replay runner uses the same invoker as the customer's first buyer on channel `replay`, delays before every call including the first, does not stop on a step that misses its expected outcome (it logs a warning), does not clear the cart, and is cancelled and awaited by reset. The command's exit codes follow `edi certify`: 0, 1 (a task failed or is unknown), 2 (the ERP mock is down). Task JSON keeps arguments as raw JSON.
- MCP server: `API_URL` (absolute) and `DEALER_TOKEN` from the environment, exit 2 without them; one `HttpClient` with a 30 s timeout; logging goes to standard error so standard output carries only JSON-RPC; every problem, timeout or connection failure is an `isError` result, never an exception; the six reads are `ReadOnly` and `Idempotent`, `set_cart_lines` is neither, nothing is `Destructive` or `OpenWorld`; every description ends by saying there is no submit tool. The in-process test hosts the real tools over anonymous pipes with `McpServer.Create`.
- Web: the WebMCP hook polls the settings and the status every 5 s only while a buyer is signed in and never in the preview; it registers when both flags are on and `document.modelContext` exists, and aborts the signal when either flag goes off, on sign-out and on unmount; its tool calls use the RTK endpoints without keeping subscriptions. The cart page polls the status every 1.5 s. The preview registers nothing, its cart sends `agentPrepared: false`, and the agent lane rows on "What is real" are Concept there. The ops Agent section's form is keyed on the two switch values so a refetch keeps the saved message. The word "Replay" appears only as the badge, the step line and the task buttons.
- Scripts: `agent-replay.sh` and `dev.sh` parse the tokens JSON with `sed`, so there is no `jq` dependency; `shellcheck` is not installed on the build machine, so both pass `bash -n` and were exercised by hand against the running stack.

Settled after the M4 review (15 findings raised by four reviewers, all confirmed by the verifier,
three of them the same defect):

- The Api's startup banner no longer prints the dealer tokens: `dev.sh` keeps the Api's output in `.run/logs/api.log`, so they would have been written to disk; `dev.sh` prints them from the ops route to the terminal only.
- A dealer token reaches only `/api/v1/agent` (`token_scope: agent`, `DealerTokenScopeMiddleware`). Before, it was a full buyer credential that could call `POST /api/v1/orders`, which the "no submit" wording of `docs/AGENT_SAFETY.md` did not cover.
- A request of updates and removes is not held to the line cap, which had attributed its error to `changes[-1]`.
- A cancelled call is audited as `error`; before, `OperationCanceledException` skipped the audit row.
- `Cart.agentPrepared` is required in the contract and the preview's cart presenter sends it.
- The WebMCP hook skips the settings poll when signed out, as it already did the status poll, and its tool calls no longer keep RTK cache subscriptions.
- The agent gate spec restores both switches and resets after every test.

## Polish (M5)

The last milestone adds no feature. Defaults chosen while making the demo presentable; the demo
script is `docs/DEMO_SCRIPT.md` and the reference set is `docs/ARCHITECTURE.md`,
`docs/SECURITY.md`, `docs/AZURE_MAPPING.md` and the study guide in `docs/PLATFORM_NOTES.md`.

- **Built by three lanes from one brief, as M4 was:** reference documents and ADRs; the accessibility and tablet pass; the demo script, screenshots and demo-track spec after the UI was final. The integrator wrote the README, this section, the gaps, the changelog and the walkthrough, then a review and the gate followed.
- **No concept screens.** The specification allows up to three; none was added. Every beat of the demo is built, and a mock-up that is not demoed costs rehearsal time and invites "why not build it". The only Concept entries remain the agent-lane rows of the preview's "What is real" page, because the preview has no Api.
- **Lighthouse stays a manual run** (`docs/KNOWN_GAPS.md`): `lighthouse` and `@axe-core/playwright` are outside the approved stack and were not added. The automated stand-in is `tests/e2e/support/a11y.ts`: images, accessible names, heading order, landmarks, WCAG contrast on solid backgrounds, keyboard focus and tablet overflow, run over every page in both modes plus a keyboard-only order flow. What it does not cover is listed in the file and in the gaps.
- **Tablet widths are 820 by 1180 and 768 by 1024, portrait,** with no horizontal overflow and 44 px controls; the phone profile (Pixel 7) stays in the preview suite. The fixes were layout only: tables become scroll containers up to 1024 px, textareas get the control height and focus ring, long tokens wrap. No colour needed changing.
- **Screenshots are captured by a committed Playwright config** (`npm --prefix tests/e2e run screenshots`, 1280 by 800, device scale 1, after a reset) so they can be re-taken after any UI change, and each is under 150 kB. The ops console shot uses a 1280 by 1500 viewport; the audit-log shot is clipped to start below the Dealer tokens table and the spec asserts that geometry. No token appears in any picture and no console is captured.
- **The demo script is proven by `tests/e2e/specs/demo-track.spec.ts`,** which exercises the five beats of the three-minute track on the same stack and asserts their key outcomes. The order numbers in the script assume a fresh reset and the beats in order; the script says to read them from the screen otherwise. The latency step of beat 3 is marked droppable because the warm price cache answers at once after a reset.
- **The fresh-clone gate ran in the assistant's scratch folder** with the network allowed for `./setup.sh` only, which is the documented one-time network step. The assistant cannot switch this machine's network off for one process, so "a run with the network off passed" is a pre-flight checkbox for Brandon, together with the tablet cache, the recordings and Lighthouse.
- **`v1.0-demo` is an annotated local tag on the gate commit.** Pushing it, like pushing the branch, waits for Brandon's word; once `main` carries the tag the published preview's footer commit equals it after the Pages deploy.
- **The printable one-pager is `docs/ONE_PAGER.md`** with two QR codes; `web/scripts/write-qr.mjs` took a file-name argument so `docs/repo-qr.svg` joins `docs/preview-qr.svg`. The 90-second fallback recording is Brandon's and stays out of git (`*.mp4`, `*.mov`, `*.mkv` are ignored).
- **The preview bundle was not split.** The one 547 kB chunk loads once and is cached by the service worker; the demo does not feel it, so the M3 gap stays open rather than adding route-level code splitting at the end.
- **ADR-0001 to ADR-0006 are accepted** with a "Finalized in M5" section each that says what later milestones changed and names the file that implements the decision today; the draft dates stay in the status line.
- **`docs/SECURITY.md` is the general threat model and `docs/AGENT_SAFETY.md` stays the agent lane's.** Azure service names are written plainly in `docs/AZURE_MAPPING.md` because they are deployment targets; the "modeled on public documentation of X; not affiliated with X" phrasing is for the platforms the POC imitates. The study guide claims only what the recorded lookups cover and says so where they are silent.
- **`ApiFactory.ClearErpFaults()` closes the read circuit breaker.** The resume tests cut the ERP off on purpose; those failures stayed in the breaker's ten-second sampling window and, in the order xunit ran the class from a fresh clone (the order differs by checkout path), opened it during the next test's dispatch, so the "restarted" dispatcher met an open breaker and the order stayed `Queued`. A host that takes over after a stop starts with a closed breaker; the fixture now models that, the `ErpDown` setter already did, and no production code changed. Found by the fresh-clone gate run, which failed twice on this before the fix.
- **A timing assertion that fails under test load is re-run on a quiet machine and recorded, not loosened.** `OpsResetTests` measured a 5334 ms reset once in the fresh-clone gate, while four test hosts were migrating and seeding at once; the five-second budget is the spec's, so the test stays as it is, the gate evidence names both runs and `docs/KNOWN_GAPS.md` carries the mechanism and the remedy.
- **The M3 walkthrough's description of control-number allocation was corrected** (`INSERT OR IGNORE`, `UPDATE` and a read, not `UPDATE ... RETURNING`); walkthroughs are history but must not describe code that never existed.

## Dark theme (after M5)

- **Colours are CSS custom properties (`--color-*`) in `web/src/index.css`.** One set of role names
  (background, surface, text, brand, status pairs) lets a second palette override values without
  touching any component stylesheet.
- **`<html data-theme="light|dark">` always carries the effective theme.** The attribute is set
  from the stored choice or the system scheme, so CSS needs one dark block and no
  `prefers-color-scheme` duplicate that could disagree with it.
- **The stored choice is `localStorage` key `northwoods-theme`, `light` or `dark`; absent means
  System.** Removing the key for System keeps "follow the machine" as the default state, with no
  third stored value to migrate.
- **A sun/moon switch (`role="switch"`, `aria-checked`) replaced the Theme select on 2026-12-12 at
  Brandon's request.** Two states instead of three: following the operating system is the default
  until the first click, the icon shows the theme in effect, and clearing the stored key restores
  the default; a select read three states to a screen reader but took two actions to use, the
  switch takes one.
- **The switch morphs with CSS transitions and a twinkle keyframe, all disabled under
  `prefers-reduced-motion`; no animation library.**
- **The switch's focus ring is the on-brand colour,** not `--color-focus`, because the ring sits on
  the brand header, where `--color-focus` measured 2.57:1 in light on the green of the time.
- **No inline script before first render.** `startThemeSync()` runs before React mounts, which is
  enough for this client-rendered app and keeps the page free of inline scripts; a pinned dark
  choice on a very slow load can flash the light palette for one frame.
- **The light palette keeps the old values; near-identical shades were merged.** Four warning
  backgrounds, four warning texts, two danger texts and two neutral pairs became one token each,
  within a few units of each other, and the ERP tag's border now uses the warning text colour
  instead of a third amber. The eleven light screenshots stand; no contrast pair got worse.

## Customer Solutions surfaces (after the palette)

- **Three lanes built in parallel and merged as one change.** Production support, configurator
  and e-commerce lanes owned disjoint files (pages, their CSS and tests, one new Playwright spec
  each); the shared pieces (`ErrorPanel`, `ConfirmDialog`, `problemSentence`) were written first.
  One review and one gate for the three, because the demo cut-line is Sunday noon and three
  serial gates would have cost the evening.
- **Every request error goes through `ErrorPanel`.** One sentence from the problem's title and
  detail, then the trace id with a copy button; the panel is the alert, nothing nests inside a
  status region. `describeProblem` stays for the WebMCP tool results, which are text.
- **Reset confirms in a native `dialog`,** opened with `showModal` where it exists and the `open`
  attribute otherwise (jsdom), Escape cancels, the cancel button takes focus first, and the dialog
  closes on a failed reset too so the error panel can be read.
- **The stepper has one node per timeline event.** `DispatchPending` and `NaiveRetry` show as
  retried, `DeadLettered` as failed, the last event of a Queued order as current; unknown steps are
  split from CamelCase into words. Its summary says "Order shipped", not the bare status word, so it
  does not repeat the status badge.
- **Three chaos presets and no "clear" preset.** The banner's "Clear chaos" is the one way out, so
  no two buttons share a name. Each preset sends every field with explicit values and refills the
  raw form; the banner and the form share one mutation cache key, so a failure is reported once, by
  the form. The outbox tile counts come from two list calls (Pending and Failed).
- **Handing: "right" means the latch is on the right and the hinges on the left,** matching the
  handle placement the drawing already had.
- **A double bore is a deadbolt, not a double door.** The catalog's `bore: double` option means two
  lock holes; the drawing adds a deadbolt above the handle and the geometry model has one leaf. A
  real double-door option would be a Domain change.
- **The swing is SVG geometry animated from the toggle,** 450 ms with an ease-out over
  `requestAnimationFrame`, one jump under `prefers-reduced-motion` or where frames are missing.
  Polygon points cannot be transitioned in CSS, and Three.js (stretch S1) would be a dependency
  outside the approved stack.
- **The slab is a polygon** with `data-width-in` and `data-height-in` instead of width and height
  attributes; the drawing's fills and strokes use the surface and text tokens, so both themes
  render it and `--color-preview-bg` is gone.
- **Sizes and Bill of materials sit in open `details`.** The lead time, quantity and "Add to cart"
  moved into the sticky "Order summary", which shows the total as "Total $x" so the existing exact
  text queries keep one match. Under 768 px the bar's height is written to a root custom property
  and to `scroll-padding-bottom`, so a focused control is never under it.
- **"Fix" focuses the first `optionId` of the violation;** for a radio group the checked radio.
- **BOM rows carry a SKU button,** so the exploded view answers both hover and focus; the caption is
  text, never colour alone.
- **Checkout validates inline with `noValidate`:** "Enter a PO number." and a live counter instead
  of the browser bubble; the job-name hint is generic ("Some customers need a job name on every
  order."); server field errors sit beside their fields and everything else goes to the panel.
- **"Reprice now" re-reads the cart and reads the result.** Success is claimed only when the read
  succeeded and no line is stale; otherwise the status line says the ERP was not reached or still
  has no live price. The button uses `aria-disabled` while running and focus moves to the status
  line, because the button leaves with the stale lines. The stale notice and the result share one
  live region.
- **The catalog is a card grid,** with the count in its own line ("12 products"), the page counter
  without the total, `aria-busy` on the product region with text-free skeleton cards, and the
  search debounce remembering the last text it wrote so "Clear filters" is not undone.
- **The home cards keep their headings and rename their links** ("See the catalog", "Open the door
  builder", "Review your cart") so the hero's "Configure a door" and "Browse products" are unique.
- **Sticky columns scroll inside themselves** (`max-height: calc(100vh - 2rem); overflow-y: auto`)
  with padding for the focus ring, so a tall summary never hides a focused field.

## Palette (after the theme switch)

Superseded in part by "Palette, second pass" below: the light theme's header and page are now
white, and the header focus ring is 4.63:1.

- **The brand colours are navy, red and white, modeled on the public brand of a real company at
  Brandon's direction on 2026-12-13.** The company is not named here or anywhere in the repository;
  the build specification records the waiver of its "no real colours" rule and the one browser
  visit to that company's public home page that read its colours. Nothing else was taken: no name,
  logo, text, image or catalog item. The header badge "Demo: fictional company and data" stays.
- **Navy for the header and the footer; red for primary actions, pressed filter chips and the
  badges; white surfaces on a cool off-white page; near-black text.** `--color-brand` is the navy
  (`#0f1636` light, `#161d4a` dark), `--color-brand-strong` and `--color-accent` are the red
  (`#d41a2f` light, `#d4262e` dark) with white on both. The red is darker than a typical brand red
  so that white text reaches 5.27:1 in light and 5.10:1 in dark; the status colours are unchanged.
- **Primary buttons, link buttons and pressed chips use `--color-brand-strong`; the footer uses
  `--color-brand`.** Two lines in `Shared.module.css` (`.primary`, `.linkButton`), the pressed
  chip in `CatalogPage.module.css` (its navy fill vanished against the dark surface at 1.05:1,
  red stays at 3.30:1), the `.footer` rule in `Layout.module.css` and the glow line in
  `ThemeToggle.module.css`; no other module changed.
- **The sun's glow is the warning palette's amber,** because the accent is now red and a red sun
  reads as an alarm.
- **The focus ring on the header is now 3.81:1 in light and 7.23:1 in dark,** so the earlier gap
  of 2.57:1 on the green header is closed without a second ring colour.

## Palette, second pass (after the Customer Solutions surfaces)

This supersedes the navy-header, off-white-page and 3.81:1 focus-ring lines of "Palette (after
the theme switch)".

- **The light theme's header is white, not navy.** Brandon checked the merged palette against the
  brand it is modeled on and the header was wrong: that brand's header is white with a red
  wordmark, dark navigation text and red buttons, and its navy sits in the footer. The light
  theme now follows that: a white header with navy text (17.67:1), a red wordmark (5.27:1), a red
  2 px underline on the current navigation link, a 1 px border below the header, a white page and
  the navy footer. No further visit to the company's site was made; the same screenshot taken on
  2026-12-13 was re-read.
- **The dark theme keeps its navy header, with a white wordmark.** Red on the dark navy is 3.15:1,
  enough for the 20 px bold wordmark but with no margin, so the dark wordmark is white (16.05:1).
  The border below the header, the red underline on the current navigation link (3.15:1 on the
  navy, above the 3:1 line for a non-text mark, and the link is also bold) and the focus-colour
  ring apply in the dark theme too; its colours are otherwise as before.
- **Three tokens carry the chrome: `--color-chrome`, `--color-on-chrome` and `--color-wordmark`.**
  The header and the theme switch read them; `--color-brand` stays the navy for the footer and the
  flow strip, `--color-brand-strong` stays the red for actions. The page background
  `--color-bg` is white in light, since the brand's page is white; the cards keep a border to
  stand off it.
- **The header focus ring is the focus colour in both themes,** 4.63:1 on the white header and
  7.23:1 on the dark one, instead of the white ring that vanished on white.

## Public presentation (after the palette, second pass)

- **The README's first screen carries the live link and one picture.** A link row and the configurator screenshot sit under the demo disclaimer; the overview paragraph and the counts line are unchanged. Reason: the live preview and the first picture were 20 and 135 lines below the fold.
- **A root `SECURITY.md` points at `docs/SECURITY.md`, and GitHub private vulnerability reporting is on.** No email address and no response time are promised.
- **A "More from the same author" section links the other public repositories and the resume site.** Link text is generic and names no company.
- **The live preview carries a description and Open Graph tags with a 1200x630 card.** The card is a crop of the committed home screenshot, so a pasted link unfurls with the demo badge visible; the og:url and og:image are absolute because unfurlers do not resolve relative paths. The title and description repeat the fictional-company disclaimer in plain words.

## Guided tour (after the public presentation)

- **The preview has a guided tour; the full build has none.** Eight stops, from the home page to
  the What is real page, each pointing at one element with a spotlight and a short card. The
  audience is a reviewer opening the Pages link, often on a phone, for about three minutes; the
  full build is demonstrated by a person with `docs/DEMO_SCRIPT.md`. `Layout` mounts the tour
  only when `isPreview` is true, and the start links show only then.
- **Hand-written, no library.** The rail, the spotlight and the step list are about 300 lines
  under `web/src/tour/`; a tour library would be a dependency outside the approved stack for a
  feature this small, and the ones with the best accessibility are dual-licensed.
- **The tour is opt-in and never starts by itself.** A "Take the tour" link in the header and one
  in the home hero open it. Unsolicited tours are dismissed; a link that a README or a reviewer
  can follow is not.
- **The open stop lives in the URL (`#/configure/entry-door?tour=rules`),** so every stop
  deep-links, a reload keeps it, and Back and Next are ordinary navigations. Nothing is stored.
  Sign-in and checkout keep the parameter across their redirects (`keepTour`); a stop whose
  page the viewer has left offers a button to go back to it instead of closing.
- **The viewer clicks the page's own controls; the tour only points.** Each stop names what to
  try and waits: the rule list, the checkout form and the mapping table become the target when
  they appear. No control is driven for the viewer, so nothing the tour shows is staged.
- **Each stop carries the class of its screen from `screens.ts`,** the same table the What is real
  page shows, so the chip can never disagree with the label on the page.
- **The rail docks and reserves its space instead of floating.** A right rail above 1024 px, a
  bottom sheet at and under it; the rail reports its size as `--tour-inset-right` or
  `--tour-inset-bottom` and `index.css` pads the body by it, so no target is ever under the rail.
  The configurator's sticky summary bar sits above the sheet for the same reason.
- **The spotlight is a ring with a dimming shadow and takes no pointer events,** so every control
  under the dimming still works and the ring never traps focus. Dimming has a switch in the rail.
  Under `prefers-reduced-motion` the ring neither moves nor pulses and scrolling is instant.
- **Esc closes the tour from anywhere; the rail's title takes focus when the tour opens,** and a
  polite status line announces each stop. The rail is a complementary landmark, not a dialog,
  because it must not take the page away from the viewer. The arrow keys move between stops only
  while the rail has focus, since on the page they belong to the radio groups and selects. When
  the tour closes, focus returns to the header's launcher. A collapsed "All stops" list in the
  rail jumps to any stop, so a reviewer with one minute can go straight to the rules or the EDI.
- **The ring pulses twice and stops.** A pulse that never ends is moving content over five
  seconds without a pause control (WCAG 2.2.2); two cycles draw the eye to a new target and end.
- **The EDI playground's sample picker is capped at 22 rem.** Its option titles made the page 708
  px wide on a 412 px phone: mobile browsers size the layout viewport from the content's
  min-content width, where a percentage cap counts as auto, so the cap had to be definite. The
  tour sends phones to that page, which the gate had not covered before.

## Acknowledged against invoiced (after the guided tour)

The variance report measures each PO line against the contract price. It does not say what the
partner was told: inside the tolerance the 855 accepts the PO price, the order chain reprices
through the ERP at contract, and the 810 bills the order's price, so the acknowledgment and the
invoice can disagree on a line the report shows as `accepted`. This section adds a read-only
comparison of those two documents, and nothing else.

- **One new ops route, no change to a merged contract.** `GET /api/v1/ops/edi/reconciliation`
  with optional `partnerId` and `documentId` returns one row per PO line of every `Ordered` 850
  and per-partner totals; the EDI documents page reads the partner view and the document page the
  one-document view. The existing report and document routes keep their shapes.
- **No new table.** A row is computed from what is already stored: the mapping JSON of the 850
  (the price each line was acknowledged at), the order's lines (the price the ERP confirmed, which
  is what the 810 carries, so the row names the invoice number) and the order's invoice state.
  Held, rejected, duplicate and failed documents have no order and no row.
- **Lines match by product and unit.** The cart merges plain lines of one product and unit, so
  two PO lines of the same product cannot be told apart in the order; they are `ambiguous` and
  left out of the totals rather than apportioned by a rule nobody agreed.
- **Six comparison states, and an absent document is never a zero.** `matched` and `differs`
  need an invoice; an order without one is `pending`; a line the 855 rejected is `rejected`; a
  line whose order line is missing is `unmatched`. Totals count `pending` and `ambiguous` lines
  beside the sums so a quiet total cannot hide an unfinished order.
- **The delta is `(acknowledged - invoiced) x quantity`**, earlier stage minus later, signed, two
  decimals; a partner total carries the net and the sum of absolute deltas so two lines that offset
  each other still show, and one currency, the order's. The PO-against-contract impact of the
  variance report is a different measure and is never added to this one.
- **A pure calculator in `src/Edi/Reconciliation`, written test-first;** the Api reader only loads
  the documents and orders and maps the result onto the contract. The playground does not run it:
  the preview keeps no orders and no invoices, so it has nothing to compare (`docs/KNOWN_GAPS.md`).

## Within-tolerance price (after the reconciliation)

The reconciliation showed the 855 and the 810 disagreeing on a line the variance report calls
`accepted`: inside the tolerance the 855 accepted the PO price and the invoice billed the contract
price. Which price governs inside the tolerance is a partner question, so it became a profile field.

- **`withinTolerancePrice` is `po` or `contract`, and a profile that leaves it out means
  `contract`.** The tolerance decides whether a line needs review; it never decided what the
  customer pays, since the order chain has always repriced at the contract. Under `contract` the
  855 says `IP` at the contract price, so the acknowledgment, the order and the invoice agree; under
  `po` the 855 says `IA` at the PO price, the behaviour until now. The variance row stays `accepted`
  with the same percentage and impact either way, so the report and its totals do not move.
- **BIGBOX is pinned to `po`.** Flipping it would change the golden 855 of the price-variance
  fixture and remove the $9.90 line the reconciliation exists to show. The pin is one line in the
  profile, and the demo script says so.
- **No contract change.** The partner summary the API and the preview return does not carry the
  field; the profile JSON is its only home, and its effect shows on the 855, the document page and
  the reconciliation. Adding it to `EdiPartner` would have touched a merged schema for a value no
  screen displays.
- **A fourth test partner.** `CONTRACTPART` in the integration host is BIGBOX's profile without
  the field, on the HOMETOWN customer, so one test proves 855 = order = 810 for a line inside the
  tolerance while BIGBOX keeps proving the gap. Its 850 is the price-variance certification
  document with the first line repriced to 1.5 percent above the contract.

## Need-by dates and quote outcomes (after the within-tolerance price)

The plan's "missed opportunities" half asked two things the storefront could not answer: can this
door be on site by the day the job needs it, and which quotes never became orders. Both are built
web-only, from the data the pages already hold, with nothing new stored on the server.

- **Need-by is a date the buyer types, checked in calendar days.** The configurator's summary and
  the cart's order summary take one date, "Needed on site"; the page adds the lead time to today
  and says whether the door is ready in time and by how many days. Calendar days, because the demo
  has no plant calendar, stock or capacity source; the note under the field says so and the block
  is labelled simulated. The date lives in `sessionStorage` so the configurator's entry carries to
  the cart and dies with the tab; nothing is sent to the Api and no contract changes.
- **A stock line ships from stock.** A cart line without a configuration has no lead time, so it
  counts as zero days; the slowest configured line sets the order's earliest ship date and is
  named. An order of stock lines alone reads "ships from stock".
- **Quote outcomes is the one Concept screen, and it is math over a fixture.** The plan wanted an
  opportunity ledger, a migration and events the configurator would write. The demo does not
  produce that data, so the page carries the ribbon, computes over twelve synthetic quotes, and
  lists what a real one needs. The math is the part worth testing: a quote younger than the
  maturity window (14 days) is not counted whatever happened to it, so quick wins do not flatter
  the rate; a revision collapses into its original and counts once, with the latest outcome; a
  declined quote without a reason and an open mature quote are both "unexplained", the bucket to
  chase. Rates are shown per cohort week of creation, not by outcome date.
- **No EDI need-by yet.** The inbound 850 already carries a requested delivery date and the same
  function could flag an EDI order whose date beats the lead time, but the order's lines do not
  hold a lead time today. Recorded in `docs/KNOWN_GAPS.md`.
