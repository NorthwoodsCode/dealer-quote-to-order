# Known gaps

Work that is out of scope for the milestones merged so far, listed here instead of as TODO
comments (operating rule 6). Each line says which milestone closes it, or that it needs a decision.

## After the need-by dates and quote outcomes

- **The need-by check counts calendar days.** The lead time is added to today with no plant
  calendar, holidays, stock position or capacity, and the cart's earliest ship date is the slowest
  line's, as if every line were made at once. A real check reads the plant's promise date. Needs a
  decision on where that comes from (the ERP's available-to-promise, or a dealer calendar).
- **The need-by date is not part of the order.** It lives in the browser's `sessionStorage` and is
  never sent to the Api, stored on the order or written to the ERP. The 850 reader already maps
  the partner's requested delivery date (`DTM*002`, `MappedPurchaseOrder.RequestedDeliveryDate`)
  but nothing compares it with the lead time or carries it onto the order. Carrying the date
  through the order and the EDI lane is the natural next step; it changes the order contract, so
  it is asked for, not assumed.
- **"Today" is read when the field renders.** A tab left open past midnight shows yesterday's
  ready-to-ship date and `min` until something re-renders. Acceptable for a demo.
- **The storefront keeps no quote ledger.** The quote outcomes page is a Concept over a fixture of
  twelve synthetic quotes; no configured door is recorded as a quote, no decline or reason is
  captured and the maturity window is a constant. The page lists what it needs to become real.
- **The preview's quote outcomes page is the same fixture.** It is Concept in both modes; nothing
  in the preview's local backend feeds it.

## After the reconciliation

- **BIGBOX stays on `withinTolerancePrice: po`.** A new partner gets `contract`, which makes the
  855, the order and the 810 agree (ADR-0009); the demo partner keeps the earlier behaviour so the
  reconciliation has a difference to show and its golden 855 stands. Flipping it is one line in
  `edi/partners/BIGBOX.json` plus that golden file and the demo script. The owner's call.
- **The invoiced price is the order line's price.** The mock ERP invoices the order's amount and
  the 810 is written from the order's lines, so the reader compares against those and names the
  invoice number rather than parsing the 810 back. Against a real ERP the invoice would be read
  from the 810 or the ERP's own record.
- **Partial invoices, credits, revised acknowledgments and a second currency never occur** with
  the mock, so the reconciliation has no state for them; `ambiguous` and `unmatched` are the only
  defensive states, and a partner total is per currency so a mix would show as two lines.
- **The preview has no reconciliation.** It keeps no orders and no invoices; the playground still
  shows the PO, contract and accepted price of every line, which is the acknowledged half.

## After the guided tour

- **The full build has no tour.** The eight stops are written for the preview's labels; a full-mode
  tour would need its own stops for the ERP, the outbox and the agent lane. Needs a decision.
- **The tour never drives a control for the viewer.** A stop waits for the viewer to act; there is
  no "do it for me" button and no advance on an observed result. Chosen, not missed, so nothing
  shown is staged; a follow-up could add it as an explicit button.
- **No per-stop analytics.** Starts, completions and drop-off are not counted; the live site counts
  only page views and simulated orders. Needs a decision.
- **The spotlight follows the window, not an inner scroll box.** A target inside the
  configurator's scrolling side column is measured on every scroll event, so the ring keeps up,
  but a target clipped by that column's edge is drawn clipped as well.

## After the Customer Solutions surfaces

- **Fiberglass and steel look the same in the drawing;** the finish drives the fill and the old
  material tint is gone.
- **"Fix" focuses only the first option of a violation,** which may not be the control the buyer
  wants to change (the fire rating rather than the material).
- **The bottom summary bar's inset is not exercised by a test.** It relies on `ResizeObserver` and
  `matchMedia`, which jsdom lacks, and no Playwright spec checks the configurator at 375 px.
- **"Reprice now" re-reads the cart; it does not force the ERP.** A price cached within the last
  30 s comes back from the cache, so a stale line turns live only when the cache row has aged or
  the ERP answers again; the status line reports what came back.
- **The exploded view is hidden under 1024 px** and has no touch path to the caption other than
  the SKU buttons.
- **The stale-price chip carries no time,** because cart lines do not carry `priceAsOf` in the
  contract.
- **The new layouts were checked by axe and the contrast script, and by eye only in the light
  screenshots;** the dark theme of the home, cart and configurator workbench has no committed
  picture.
- **The lane specs share one Api.** Run against a stack another suite is resetting they fail at
  random (order numbers off by one, an order left Queued); the gate runs them alone.

## After the dark theme

- **The contrast check covers dark only where the specs run it.** `checkContrast` in
  `tests/e2e/support/a11y.ts` runs in the dark theme on the storefront pages, the sign-in page, the
  ops console and the EDI playground; the two EDI document pages and the keyboard-only flow run in
  light only. Its limits stay (solid backgrounds only; no hover, active or error states reached by
  interaction, no text over images or gradients). Palette ratios were computed by script for the
  token pairs, not for every state of every control.
- **The warning box border measures 1.56:1 on its background** (`--color-warning-border` on
  `--color-warning-bg` in light); it is decorative, the box is identified by its text, and it was
  so before the palette work. The header focus ring, 2.57:1 on the old green, is 4.63:1 on the
  white header and 7.23:1 on the dark one and no longer a gap.
- **Eleven of the twelve committed screenshots are light.** Only
  `docs/screenshots/configurator-dark.png` shows the dark theme, scrolled past the header; re-take
  the others in dark if a dark deck is wanted.
- **A pinned dark choice can flash the light palette for one frame on a cold load,** because the
  attribute is set by the bundle and not by an inline script in `index.html`.
- **Native controls follow `color-scheme`,** so scrollbars and the popups of the remaining selects
  (product, configurator, cart, ops and EDI pages) depend on the browser; the pre-flight checklist
  pins the theme that was rehearsed.
- **There is no control to go back to following the system theme.** After the first click the
  choice is pinned; clear the browser's `northwoods-theme` key to follow the operating system
  again.
- **The switch's morph and twinkle are not covered by the automated checks.**
  `tests/e2e/support/a11y.ts` does not test motion; that the reduced-motion media query turns every
  transition and animation off was checked once in Chrome with an emulated reduced-motion setting,
  not by a test.
- **The door preview and status badges have no separate dark audit;** they use the same tokens as
  the rest of the page and are covered only by the page-level contrast check.

## After M5

- **Lighthouse is not run by the tool.** `lighthouse` and `@axe-core/playwright` are outside the
  approved stack. Brandon runs Lighthouse by hand against the published preview and the local
  storefront; the automated stand-in is `tests/e2e/support/a11y.ts` (images, accessible names,
  heading order, landmarks, WCAG contrast on solid backgrounds, keyboard focus, tablet overflow and
  control height), which does not cover screen-reader output, text over images or gradients,
  element opacity, hover and active states, 400 percent zoom reflow, motion, or states reached
  only after an interaction (dialogs, error states).
- **Tables narrower than 1024 px are `display: block` scroll containers.** Some browsers and
  screen readers drop table semantics for a block table, and the scroll region itself is not
  keyboard-focusable, which an audit tool may flag; the layout fix was preferred over a
  responsive re-layout of every table at the end of the build.
- **The network-off run, the tablet cache, the recordings and Lighthouse are manual** pre-flight
  items in `docs/DEMO_SCRIPT.md`. The assistant cannot switch this machine's network off for one
  process, so the fresh-clone gate ran with the network available for `./setup.sh` only.
- **The latency step of beat 3 is droppable.** After a reset the price cache is warm for the demo
  customers, so a slow ERP does not show on the product page until the cache row ages past 30 s;
  the script says the provenance label tells where the price came from and marks the step optional.
- **Nothing in the ops console says that pre-fix mode and the lost-Confirm chaos must be set
  before the order is placed.** The demo script carries the order of operations; a hint on the
  console would be a small UI change.
- **`agent-prepared-cart.png` shows the banner, not the "Replay" badge.** The badge lasts about
  five seconds and its timing is not deterministic enough for a committed picture; the demo-track
  spec asserts the badge live.
- **The preview bundle is still one 547 kB chunk** (see "After M3"); route-level splitting was not
  done in M5 because the service worker caches it after the first visit and the demo does not feel
  it.
- **The integration suite asserts wall-clock budgets under test load.** `OpsResetTests` and
  `ResetExtensionTests` require a reset under 5000 ms, `ResiliencePipelineTests` and
  `ErpClientHardeningTests` require the read budgets to hold within 1100 to 1200 ms, all while
  up to four test hosts (one `ApiFactory` per class, xunit's default parallelism on four cores)
  migrate, seed and warm their caches at once. One fresh-clone gate run of M5 measured a 5334 ms
  reset and failed that one test; the re-run and every earlier run passed, and the dev stack
  resets in 1.2 to 3.2 s. The budgets are the spec's and were not loosened. The remedy is a
  serial test collection for the timing classes, or a quiet host for the gate run; neither was
  done at the end of the build, so the suite keeps this low-rate flake.
- **The demo script has no live-model beat.** No model runs in the repository; beat 5 is the
  recorded replay, and a live run through an external MCP client with a dealer token is the
  presenter's to bring and rehearse (`docs/AGENT_SAFETY.md`).

## After M4

- **No model runs in the demo.** The recorded transcripts in `evals/tasks` are authored by hand and
  shown with the "Replay" badge; a live model needs an external MCP client with a dealer token and
  is the presenter's to bring. M5 kept the demo script to the replay (see "After M5").
- **The rate limiter is in memory and per process.** A restart forgets it, and two Api hosts would
  each allow the full rate.
- **A body the framework cannot parse is not audited.** A malformed JSON body to a tool route is a
  400 from ASP.NET Core before the tool layer runs, so it leaves no `AgentAudit` row; everything the
  tool layer can see is audited.
- **Dealer tokens never expire** while the admin token stands, and they travel in the MCP client's
  environment. They reach only the agent routes.
- **BigBox has no buyer user**, so its dealer token is listed and authenticates nobody (401). Add a
  buyer to the seed if a third dealer is wanted in the story.
- **A replay adds to whatever the cart holds.** Replaying onto a prepared cart doubles the
  quantities; the operator resets first, as the evals README and the replay script say.
- **The MCP server has no retry.** A down Api is an `isError` result per call. CI exercises the
  server in process over pipes; the stdio subprocess was exercised by hand.
- **WebMCP is exercised against a fake model context.** The origin trial is not on the build
  machine's Chrome, so Vitest and the browser spec inject `document.modelContext`; the real one is
  verified from the published documentation only (`docs/PLATFORM_NOTES.md`).
- **Configurable products cannot be ordered by an agent.** `set_cart_lines` refuses them; configuring
  a door needs the storefront.
- **The seeded history order is unknown to the ERP mock**, and `list_recent_orders` and the agent's
  order lookups are not paged.
- **The audit log has no retention or export.** It is a table behind the ops role, cleared by reset.
- **A call cancelled after the cart was saved is audited as `error`** with the cancellation as the
  reason; the cart change stands.

## After M3

- **The three M3 zones were not hand-written.** The spec reserves `SegmentReader.Split`,
  `Sscc18.CheckDigit` and `reports/edi_price_variance.sql` for Brandon; they were stubbed with
  failing tests at stop one, and on 2026-12-11 he waived the rule for M3, as for M1, and had the
  tool write the bodies. If the hand-written proof matters later, rewrite the three by hand; the
  `SegmentReaderTests`, `Sscc18Tests` and the variance-report tests in
  `tests/Api.IntegrationTests/Edi` define them.
- **Only the first accepted 850 of an interchange is ordered.** Later transaction sets in the same
  interchange are acknowledged in the 997 and ignored by the mapper. One PO per file is the demo's
  shape; a multi-set file needs one document row per set.
- **No AK4.** Rejections are segment-level (AK3) with the detail in the message; element-level
  notes are not written.
- **Only original purchase orders are ordered.** An 850 whose BEG01 is a cancellation, change or
  replacement is acknowledged `RJ` with the purpose code in the reason; nothing is cancelled or
  changed on an existing order.
- **The playground never checks for a duplicate PO** because it holds no state, so a duplicate
  shows `AD` there and `RJ` in the inbox. The committed `duplicate-po.855.edi` golden is the
  stateless output.
- **A held document has no release action.** `hold` leaves the document `Held` with its variance
  rows and no order; an operator can only reset the demo. Needs a decision: release at the contract
  price, release as sent, or reject.
- **Preview parity is proven through the goldens, not a cross-mode run.** The Api test and the
  preview browser test compare to the same committed acknowledgments after normalising dates and
  control numbers; nothing runs both modes on the same input at once.
- **The 856 carries one average pack weight.** The mock reports a weight per pack; the writer has
  one `TD1` per shipment and spreads the lines over the packs round-robin, so the pack contents are
  a guess, not a pick list.
- **The mock invoices right after it ships.** One ship call posts the shipped and the invoiced
  event; there are no partial shipments, back-orders or credit memos.
- **The order page does not refresh itself after a ship.** The shipment and invoice sections
  appear on the next load or when the ops console links back to the order.
- **The preview calls only `BuildAcknowledgments`.** `ParseInterchange` is exported from
  `Domain.Wasm` and covered by tests, but the playground page shows the parse through the full
  result; a parse-only view (no partner) is not built.
- **The preview bundle is one 547 kB chunk.** Vite warns above 500 kB; the EDI pages and the
  bundled fixtures pushed it over. Splitting the ops and EDI routes into their own chunks was left
  out of M5 (see "After M5").
- **`edi certify` needs the ERP mock up** because every scenario reprices through the chain; exit
  code 2 says so. The command is tested in-process (`CertifyTests`), not as a child process, so the
  exit codes are asserted on the method, not on the shell.
- **The inbox watcher needs two polls to pick a file up** (it waits for the size to stop changing),
  so a file takes one to two seconds at the default interval.
- **A partner is a profile, a cross-reference and a seeded customer.** The first two are files;
  the customer still needs a seed entry in `src/Domain/Seed`, so a brand-new partner is a Domain
  change unless it reuses a seeded customer (the test partners reuse LAKESIDE and HOMETOWN).
- **GS1's check-digit page refused the documentation fetch** (403), so the SSCC-18 examples in the
  tests come from public mirrors and vendor documentation (`docs/PLATFORM_NOTES.md`); Brandon
  confirms them by hand against the GS1 page.

## After M2

- **The ERP token fetch is outside the 800 ms read budget.** The token client has its own 5 s
  timeout; a cold or expired token with a slow ERP makes the first read slow. Warm tokens are the
  normal case.
- **Chaos `down` also blocks `/oauth/token`.** As the mock contract says, so an Api with no cached
  token cannot clear chaos or reset the ERP while it is down; the cached token usually covers it, and
  otherwise the mock needs a restart (see the runbook).
- **Reset pre-warms the price and availability caches.** 128 price rows and 64 availability rows
  (122 and 61 before M4's three products) are fetched in one transaction after the ERP reset, which keeps the stale-on-error demo working on a
  cold start and costs a few seconds per reset.
- **Two Api hosts on one database both dispatch.** Rows are claimed atomically so nothing is sent
  twice, but a second host races the first for work; the tests pause one.
- **The browser suite proves two of the six gate items.** `gate-erp-down.spec.ts` (ERP down,
  Queued, delivered once) and `gate-correlation.spec.ts` (the trace id on every log row, found in
  the ops console). Latency, the lost Confirm in both modes, dead-letter with retry and the
  restart at every step are proven at Api level only; the walkthrough's "Try it" shows them by
  hand.
- **The mock does not record the trace id it receives.** The correlation gate is asserted on the
  Api's integration log; `HttpClient` propagates `traceparent` to the mock by default, and nothing
  reads it there.
- **The ops console shows a 409 alert when a Retry races the dispatcher.** The Retry button is
  hidden on `Done` rows, but a list fetched up to two seconds earlier can still show it on a row
  that has since been delivered or claimed; the alert explains and the next poll removes the button.

## After M1P

- **The preview does not run the order chain or the LAKESIDE extension.** It checks PO, job name
  and notes lengths and stores the order. A LAKESIDE buyer can submit without a job name in
  preview; the full version enforces it. The labels say the submission is simulated.
- **Lighthouse is not run by the tool.** Brandon runs it by hand against
  https://northwoodscode.github.io/dealer-quote-to-order/ and the scores go in
  `docs/walkthrough/M1P.md`; M5 added the automated stand-in (see "After M5").
- **The WebAssembly bundle is large and unoptimized.** Without the `wasm-tools` workload the
  publish is not ahead-of-time compiled or size-trimmed (about 12 MB including compressed twins);
  it loads on the first call into the rules (a signed-in catalog or product page price, or the
  configurator) and is then kept by the service worker.
- **The signed-in catalog loads the WebAssembly runtime.** The planned check said the catalog and
  cart never fetch it. The catalog shows per-customer prices, and prices come from the C# rules, so
  a signed-in catalog visit loads the runtime once; browsing signed out and opening the cart do
  not (a quantity change on a configured cart line does), and the signed-out catalog plus the empty
  cart is what the preview spec asserts. Brandon confirmed on 2026-12-11 that this stands; the
  alternative, contract prices in TypeScript, would duplicate a rule.
- **Preview data lives in one browser.** Orders, cart and session are in `localStorage`; clearing
  site data or switching browsers starts again from `P-000001`.
- **A deploy while a preview tab is open can strand that tab.** The new service worker takes
  over at once and drops the previous cache; a tab still running the old build then fetches
  fingerprinted runtime files that no longer exist until it is reloaded. Nothing prompts the
  reload. A production storefront would show an update prompt instead.

## After M1

- **The handler chain's two zones were not hand-written.** The spec reserves `HandlerBase.NextAsync`
  and `HandlerChainBuilder.Build` for Brandon; they were stubbed with failing tests at stop one, and
  on 2026-12-10 he waived the rule for M1 and had the tool write the bodies. If the hand-written
  proof matters later, rewrite the two bodies by hand; the six `HandlerChainTests` define them.
- **The browser gate proofs are narrow.** The prices-differ spec asserts only that the two
  customers' prices differ, not the amounts (those are pinned at API level for `ENTRY-DOOR-SYS`);
  the rules spec shows the two fire-rating violations in the UI, the other eight only at Domain and
  Api level; the order-flow spec submits the default door. Enough for the gate wording, thin for
  regression; widen when the configurator UI settles.
- **MockErp has no ship events.** `/_events/ship` is M3.
- **Playwright runs on the machine's Chrome unless `setup.sh` has installed the bundled
  Chromium.** The suite needs all three services; it is not part of `test.sh`'s default run.
- **The ERP token refresh at expiry is untested.** The mock's token lifetime is fixed at an hour;
  the 401 refresh path is tested instead.
- **Order detail queries log an EF Core split-query advisory.** Several collections load in one
  query; it is a log line, not a build warning, and `AsSplitQuery` is a one-line change if the
  order grows.
- **Code coverage is still not measured** (see "After M0").

## After M0

- **Code coverage is not measured.** `coverlet.collector` only works with VSTest and was dropped
  when the tests moved to Microsoft.Testing.Platform. The 85 percent gate for `Domain` and `Edi`
  needs a coverage package for the new runner; proposed `Microsoft.Testing.Extensions.CodeCoverage`,
  awaiting Brandon's approval.
- **Dealer-scoped bearer tokens are not issued.** Only the admin token exists. Dealer tokens
  (HMAC-derived from the admin token, one per customer) arrive with the MCP server in M4 (they did:
  `docs/AGENT_SAFETY.md`, section 6).
- **No Concept screen exists yet.** M1 tags ERP-sourced widgets "ERP: simulated"; the first
  whole-page "Simulated" surface (the preview backend) is M1P; M2's ops console is Real in the
  full version and a one-paragraph Simulated screen in the preview.
- **`GET /health` 503 path is untested.** It needs a database failure injected into the test host,
  which no milestone has needed yet.
- **`docs/ARCHITECTURE.md`, `SECURITY.md`, `AZURE_MAPPING.md` and `DEMO_SCRIPT.md`** are written
  by the milestones that produce their content (`RUNBOOK.md` and
  `RCA-001-duplicate-order-on-retry.md` arrived with M2, `AGENT_SAFETY.md` with M4).
- **`dev.sh` Ctrl+C handling is only verifiable from a terminal or a launcher that leaves SIGINT
  at its default.** A background job started from a non-interactive shell ignores SIGINT by
  design; SIGTERM cleanup and SIGINT through a Python launcher were both verified.
