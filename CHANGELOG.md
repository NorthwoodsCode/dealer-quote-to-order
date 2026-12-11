# Changelog

All notable changes to the Dealer Quote-to-Order POC. One section per milestone; the gate
checklist of each milestone is checked off here with the evidence.

## M2: Integration hardening and ops console (2026-12-11, branch `m2-hardening`)

Added

- Contracts: storefront v0.4.0 (`POST /orders` answers 202 `Queued`; ops routes for the
  integration log, the outbox and its retry, chaos, demo mode and the ERP orders snapshot; the
  reset description covers the log, chaos, demo mode, breaker and cache warm-up) and mockerp
  v0.3.0 (`/_chaos`, `/_reset` clears chaos, the `CUOR` line reference on `AddBatchLine` and
  `LstBatchLine`, `MockConfirmedOrno` on `GetBatchHead`, `MockLstBatchHeadByRef`).
- Api: two named ERP clients, `erp-read` (350 ms per attempt, 800 ms total, two jittered
  retries, circuit breaker with manual control) and `erp-write` (3 s per attempt, 10 s total, no
  retry); an integration log with one row per HTTP attempt (program, transaction, outcome, error
  code, duration, trace id, span id, web order number); price and availability caches keyed by
  customer, ship-to, warehouse, product, unit, currency and quantity with a 30 s TTL that answers
  `source: cache`; a background outbox dispatcher with backoff, max attempts, dead-letter and a
  wake-up; resumable dispatch that records every step and the batch number, looks the web order
  up at the ERP before creating anything, adopts batch and lines by reference and reads the batch
  status before repeating Confirm; pre-fix mode (`Demo:NaiveRetry`); the ops routes; reset also
  clears the log, chaos and demo mode, closes the breaker and warms the caches.
- MockErp: chaos controls (latency, error rate, down, one-shot `timeoutAfterCommit` that commits
  the Confirm and answers 504), `MockLstBatchHeadByRef`, line references, confirmed order number
  on the batch head.
- Web: the ops console at `/ops` (integration log with filters, outbox with retry and a
  dead-letter filter, ERP orders, chaos controls, pre-fix mode, reset); price provenance labels
  ("Price as of HH:MM, confirmed at checkout.", "(cached)", "Live price"); the cart's stale-price
  line; the order page polls while `Queued` and explains a dead letter; a W3C `traceparent` on
  every request and the trace id in every error alert.
- Tests: 93 new .NET tests (518 in all), 27 new Vitest tests (141), two new Playwright flows (16):
  the correlation id through the ops console and the ERP-down queue.
- Docs: ADR-0007 resumable dispatch, RCA-001, the runbook, M2 decisions and gaps, walkthrough M2,
  README status and label rows, Mock-prefixed names in the platform notes, status lines on
  ADR-0002 and ADR-0004.

Changed

- `POST /orders` no longer waits for the ERP: it answers 202 with status `Queued` and the
  dispatcher delivers in the background; the same `Idempotency-Key` still answers the same order.
- Outbox rows carry `Step`, `ErpBatchNumber`, `NextAttemptAt` and `TraceId`; price cache rows
  carry ship-to, warehouse and currency (the migration deletes the old rows); SQLite runs in WAL
  mode.
- Dispatcher calls run under the trace id of the browser request that placed the order.

Changed after the gate review (read-only review by five lenses, each finding verified by a
skeptic: 33 raised, 22 confirmed, none blocking, all 22 fixed)

- Dispatcher: the claim compares the last attempt time as well as the status, so a stale row
  cannot be taken twice; a cancelled dispatch releases its row; the loop survives any exception
  that is not its stop signal; pre-fix mode also restarts a manual retry.
- Ops: the retry route resets the row with the same conditional update, in one transaction with
  the order's status change, and answers 409 when the row changed under it (new test; the
  transaction closes a race the pre-push audit hit once); the integration log writes a row when
  reading the ERP's answer fails.
- MockErp contract: the chaos-injected 500, 503 and 504 answers are declared; `latencyMs`
  names the exempt control routes; new tests for a failed Confirm leaving `timeoutAfterCommit`
  set and for latency sparing the control routes.
- Web: the log filter no longer re-renders every 250 ms and withholds a transaction over 40
  characters; the order page stops polling after an error (new test); a retry refreshes the log
  and ERP panels; alerts show a trace id only when the problem carries one (new tests); the chaos
  form's "applied" message survives the reload of the new values (found by the browser suite on
  its second run, new test).
- Docs: runbook price-mismatch steps, six new M2 decisions, walkthrough wording.

Gate

- [x] Chaos latency 3000 ms: the product page renders in under 1.2 s with a stale or cached price
      and the label; no unhandled error. `Pricing/ResiliencePipelineTests` (pricing and
      availability answer from the cache as `stale` in under 1200 ms; a second read within the
      TTL answers `cache` with no ERP request); `PriceProvenance.test.tsx` and
      `ProductPage.test.tsx` for the label.
- [x] ERP down: submit returns 202 Queued; after the ERP returns the order reaches Submitted
      exactly once (the mock holds one order). `Outbox/BackgroundDispatchTests.G2_...`; in the
      browser `tests/e2e/specs/gate-erp-down.spec.ts`.
- [x] `timeoutAfterCommit` with retries: exactly one ERP order; with pre-fix mode on, two.
      `Outbox/TimeoutAfterCommitTests.G3_With_the_Confirm_response_lost_...` and
      `G3_RCA_001_reproduction_with_pre_fix_mode_...`.
- [x] Dead-letter after max attempts; Retry succeeds once chaos is cleared.
      `Outbox/DeadLetterTests.G4_...`.
- [x] A dispatcher restart between any two steps resumes without a second batch.
      `Outbox/ResumeAtEveryStepTests.G5_...` stops after each of the five ERP calls and loses each
      of the five responses; one batch, one order, both lines every time.
- [x] Every integration log row carries the correlation id visible in the browser.
      `Ops/IntegrationLogTests.G6_...`; in the browser `tests/e2e/specs/gate-correlation.spec.ts`.

## M1P: Public preview (2026-12-11, branch `m1p-preview`, published from `main`)

Added

- Preview mode: the storefront built to run entirely in the browser (`VITE_BACKEND=local`) behind
  a backend seam, with a hash router, a hand-written service worker for offline use, and a banner,
  footer and what-is-real page that label everything simulated.
- `Domain.Wasm`: the Domain rules compiled to WebAssembly, called through two JSON exports;
  twenty shared configurations compared between the Api, the Domain and the built preview.
- Storefront contract v0.3.0: the `simulated` price source.
- `scripts/build-preview.sh`, `./test.sh --e2e-preview`, the Playwright preview suite in
  `tests/e2e/preview`, a `preview` CI job and the `pages.yml` deploy workflow.
- Docs: ADR-0005, `PREVIEW_MODE.md`, M1P decisions and gaps, walkthrough M1P, README preview
  section.

Changed after the gate review (read-only review by four lenses, each finding verified by a
skeptic: 17 confirmed, none blocking, 16 fixed and one recorded in `docs/KNOWN_GAPS.md`)

- Service worker: cache lookups ignore `Vary` (the offline shell rendered blank under `vite
  preview`), precache requests bypass the HTTP cache, and a failed `cache.put` no longer fails
  the request.
- Preview backend: a configured cart line is repriced through the rules when its quantity
  changes, the empty cart keeps one id, cart-line routes answer 400 for a non-Guid id, and the
  unknown-email 404 uses the Api's wording.
- Labels: Home and Cart are Simulated screens in preview; the what-is-real and README wording no
  longer overstates parity or offline support.
- Parity: four of the twenty shared configurations now run as LAKESIDE, at quantity 25 and 10, and
  anonymously; the browser test asserts the `simulated` source and an `asOf` stamp.
- Build and CI: the Pages workflow triggers on every input of the preview build, the preview
  Playwright config reads `VITE_BASE_PATH`, Prettier ignores the published runtime, and the
  toolchain guard puts the nvm-selected Node ahead of stale PATH entries.

Changed at the publish (2026-12-11)

- Tables stay inside the screen on narrow widths (`97d3d27`): the cart's visually hidden "Actions"
  heading is absolutely positioned and escaped the table's scroll area, so the cart page was wider
  than a phone screen and the phone-profile tap on "Place order" hit the form. Found by the live
  gate run.
- The preview suite runs the order flow a second time in a `phone` Playwright project (Pixel 7
  profile), so it is seven tests (`ff130c8`).
- The Api order-flow test selects the ERP order by its own web order number; CI ran the class in
  another order than the local run and the single-order assertion failed (`2374109`).
- `scripts/audit.sh` no longer exports `TOOLCHAIN_HELPERS_ONLY` into the `./test.sh` it runs
  (`6d8516d`).

Gate

- [x] A phone-sized browser can complete sign in, configure, add to cart and submit against the
      published preview URL, with no request to another origin: `order-flow.spec.ts` in the
      `phone` project (Pixel 7 profile) against the live URL on 2026-12-11, after the narrow-width
      fix above; its request listener fails on any foreign origin.
- [x] The WebAssembly runtime is not fetched while browsing the catalog signed out or opening the
      cart (`no-wasm-on-catalog-and-cart.spec.ts`, 2026-12-11). A signed-in catalog visit loads
      it for per-customer prices; the deviation from the planned check is in
      `docs/KNOWN_GAPS.md` and Brandon confirmed it on 2026-12-11.
- [x] Reloading a nested order URL renders the order (`nested-refresh.spec.ts`).
- [x] The banner and Simulated labels are present on the pages that need them, and nothing
      claims a live ERP (`labels.spec.ts`; `web/src/app/preview.test.tsx` checks the screen
      classes against the routes).
- [x] After one online visit, the shell renders offline (`offline.spec.ts`, passing since the
      `ignoreVary` fix).
- [x] The twenty shared configurations give identical results in the Api, the Domain and the
      browser (`SharedConfigurationTests`, `PreviewFunctionsTests`, `parity.spec.ts`).
- [ ] The Pages workflow deploys from `main` (runs 48821519158 and 48824708381 green on
      2026-12-11) and the URL and build size are in the walkthrough. Only the Lighthouse scores
      remain; Brandon runs it by hand and adds them.

Evidence on 2026-12-11: `./test.sh --e2e-preview` green in one run at the local gate (425 .NET
tests, 114 Vitest tests, 6 preview Playwright specs) and again after the narrow-width fix (7
preview tests); `scripts/audit.sh` with tests passes every check, banned terms included, on the
filled list. Build: `web/dist` 5.92 MiB, of which `_framework` 5.43 MiB in 20 files (17 `.wasm`,
5.07 MiB) and the shell 498 KiB; the deployed Pages artifact is 2.2 MiB compressed. Published
from `main` (`2374109`, then `97d3d27`) at https://northwoodscode.github.io/dealer-quote-to-order/;
the seven preview tests pass against the live URL (`E2E_PREVIEW_URL`); CI runs 48820779932 and
48824708411 green.

## M1: Spine (2026-12-10, branch `m1-spine`)

Added

- Contracts v0.2.0: catalog, real-time pricing and inventory, configurator schema and validate,
  cart, orders; MockErp execute endpoint, order inspection, reset and the pricing and inventory
  mock programs.
- Domain: catalog with units of measure, per-customer contract prices with quantity breaks, stock
  levels, the price calculator, the Entry Door System configurator (15 options, 25 rules, bill of
  materials, lead times), carts, orders, web order numbers, and the handler chain (`IHandler`,
  `HandlerBase`, `HandlerChainBuilder`; the hand-written rule was waived for M1, see
  `docs/DECISIONS.md`).
- MockErp: OIS100MI batch order programs over an in-memory store, MockPricingMI and
  MockInventoryMI over the Domain seed, `/_orders` and `/_reset`.
- Api: catalog, pricing, inventory, configurator, cart and order routes; `IErpClient` over a
  resilient typed HttpClient with OAuth password grant; price and inventory caches with
  stale-on-error; the submit chain (`ValidateCart`, `RepriceFromErp`,
  `Extensions/RequireJobNameForLakeside`, `ApplyPoRules`, `PersistOrder`, `EnqueueOutbox`), the
  outbox dispatcher run inline, idempotent submit, order timeline; reset extended to the new tables
  and the ERP mock.
- Web: catalog with search and paging, product page with units, availability and prices,
  configurator with live validation, SVG door preview and price breakdown, cart and checkout,
  order confirmation with the ERP order number and timeline, order list.
- Playwright end-to-end suite in `tests/e2e` with the gate flows; `./test.sh --e2e`; CI e2e job.
- Docs: `CONFIGURATOR_RULES.md`, ADR drafts 0002 to 0004, M1 decisions, MI field lookups,
  walkthrough M1.

Gate

- [x] E2E: sign in as the Hometown buyer, configure a valid door, add to cart, submit with PO,
      confirmation shows an ERP order number that MockErp returns on lookup.
- [x] Every excludes and requires rule has passing and violating tests; every derived and adder
      rule has expected-value tests; violations show a plain-language reason in the UI; the
      constants are listed in one rules table.
- [x] Same SKU shows different prices for HOMETOWN and LAKESIDE.
- [x] Signed out: products visible, prices hidden, add-to-cart blocked.
- [x] A handler registered from `Extensions/` changes submit behaviour with zero edits to base
      handlers: LAKESIDE without a job name is rejected, HOMETOWN is not.

## M0: Skeleton (2026-12-10, branch `m0-skeleton`)

Added

- Solution layout, build configuration, central package versions, test runner on
  Microsoft.Testing.Platform.
- Contracts v0.1.0 for the storefront Api and MockErp.
- Domain seed snapshot (three dealers, three users, three warehouses, settings) with validation.
- Api: EF Core SQLite with the initial migration, startup seed, transactional reset, demo sign-in
  with cookie sessions and the admin bearer token, anti-forgery, security headers, problem details
  with trace ids, JSON console logging.
- MockErp: landing page, health, OAuth 2.0 token endpoint (password and client-credentials grants).
- McpServer host over stdio (no tools yet).
- Web: React + TypeScript storefront shell with the demo badge, home status cards and the
  "Sign in as…" page; ESLint, Prettier, Vitest, generated API types.
- Scripts: install-free toolchain guard, `setup.sh`, `dev.sh`, `test.sh`, `demo-reset.sh`,
  `scripts/audit.sh`.
- CI workflow (dotnet, web, gitleaks, dependency audits).
- Docs: `CLAUDE.md`, `DECISIONS.md`, `KNOWN_GAPS.md`, `PLATFORM_NOTES.md`, ADR-0001, walkthrough M0.

Gate

- [x] Clean clone, after `./setup.sh` has run once: `./dev.sh` brings all three processes up in
      under 60 s. Measured 13.3 s cold (fresh `.run/`, includes a 5.5 s build) on 2026-12-10.
- [x] `./test.sh` green locally: 48 .NET tests (10 Domain, 38 Api and MockErp integration) and
      14 Vitest tests, plus ESLint, Prettier and `tsc`. The CI workflow is validated locally (YAML
      parsed, every step run by hand); confirmed green on GitHub at the first publish, 2026-12-11.
- [x] Reset returns the database to seed in under 5 s. Measured 181 ms through `./demo-reset.sh`;
      the integration test asserts both the reported and the wall-clock duration.
