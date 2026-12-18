# Changelog

All notable changes to the Dealer Quote-to-Order POC. One section per milestone; the gate
checklist of each milestone is checked off here with the evidence.

## After the within-tolerance price: need-by dates and quote outcomes (2026-12-18, branch `insights/need-by-and-quote-outcomes`)

Added

- **Need-by date** on the configurator and the cart (`web/src/components/NeedBy.tsx`,
  `web/src/lib/needBy.ts`): the buyer types the date the job needs the door and the summary says
  when the configured door is ready to ship (today plus the lead time, in calendar days) and
  whether that meets the date, with the days to spare or the days late. The date lives in
  `sessionStorage` so the cart shows it again under the order's earliest ship date, which the
  slowest configured line sets and names; a stock line ships from stock. Labelled Simulated:
  calendar days, no plant calendar, stock or capacity check, nothing sent to the Api
  (`docs/DECISIONS.md` "Need-by dates and quote outcomes").
- **Quote outcomes** (`/insights/quote-outcomes`, nav link "Insights"), the one Concept screen:
  what became of the quotes buyers configured, over twelve synthetic quotes
  (`web/src/data/quoteOutcomes.ts`, `web/src/lib/quoteOutcomes.ts`). A quote counts once fourteen
  days have passed since it was configured, whatever happened to it since; a revision counts with
  its original, once, with the latest outcome; a decline without a reason is unexplained, with the
  quotes that went quiet, and those are the ones to chase. Per-week rates, the counting rules and
  what the page needs to become real (a quote ledger, a recorded decline reason, the window as a
  setting). Ribboned "Concept: not implemented" in both modes; "What is real" lists it as Concept.
- Tests: `web/src/lib/needBy.test.ts`, `web/src/lib/quoteOutcomes.test.ts`, page tests for the
  configurator, the cart and the concept page, `tests/e2e/specs/gate-insights.spec.ts` and
  `tests/e2e/preview/insights.spec.ts`.

Gate: 1034 .NET tests, 328 Vitest tests, 67 full-mode Playwright flows (Chrome) and 47
preview-mode flows green; `scripts/audit.sh` PASS.

## After the reconciliation: the within-tolerance price (2026-12-18, branch `insights/tolerance-price`)

Added

- `withinTolerancePrice` on the partner profile (`edi/partners/README.md`, ADR-0009): `contract`,
  the value when the field is left out, acknowledges the contract price on the 855 as `IP` for a
  line priced inside the tolerance, so the 855, the order and the 810 agree; `po` keeps acknowledging
  the PO price. `src/Edi/Partners/WithinTolerancePrices.cs` holds the values, `PartnerProfile`
  validates the field and resolves the default, `LineMapper` applies it. Written test-first
  (`tests/Edi.Tests/Partners/PartnerProfileTests.cs`, `tests/Edi.Tests/Mapping/PurchaseOrderMapperTests.cs`).
- `tests/Api.IntegrationTests/Edi/WithinTolerancePolicyTests.cs` with a fourth test partner,
  `CONTRACTPART` (BIGBOX's profile without the field): the 855 carries `IP` at the contract price,
  the order line carries it, the invoice bills it and the reconciliation reports every line
  `matched`; the variance row stays `accepted`. `edi certify` passes for the new partner.

Changed

- `edi/partners/BIGBOX.json` says `"withinTolerancePrice": "po"`, so the demo partner's golden 855
  and the reconciliation's $9.90 line stand (`docs/DECISIONS.md` "Within-tolerance price").

Gate: 1034 .NET tests, 303 Vitest tests, 65 full-mode Playwright flows (Chrome) and 45
preview-mode flows green; `scripts/audit.sh` PASS.

## After the guided tour: acknowledged against invoiced (2026-12-18, branch `insights/reconciliation`)

Added

- `GET /api/v1/ops/edi/reconciliation`: one row per PO line of every inbound 850 that produced an
  order, the unit price the 855 acknowledged against the unit price the 810 invoices (the order
  line's price, with the invoice number), the signed delta `(acknowledged - invoiced) x quantity`
  and one total per partner and currency: lines compared, differing, pending, ambiguous and
  unmatched, the net and the sum of absolute deltas. Filters by partner and by document.
  Contract first (`contracts/storefront.openapi.yaml`), then `tests/Api.IntegrationTests/Edi/ReconciliationTests.cs`,
  then `src/Api/Edi/ReconciliationReader.cs` (`docs/DECISIONS.md` "Acknowledged against invoiced").
- `src/Edi/Reconciliation`: `LineReconciler` attributes order lines by product and unit, marks two
  PO lines of one product `ambiguous` instead of apportioning them, keeps an order without an
  invoice `pending` instead of counting a zero, and rounds the delta half to even;
  `ReconciliationTotals` sums the compared lines. Written test-first
  (`tests/Edi.Tests/Reconciliation/LineReconcilerTests.cs`).
- The EDI documents page gained an **Acknowledged against invoiced** section under the variance
  report: the partner sentence, an **Only differences** switch and the table; the document page
  gained the same table for its own lines with the first differing line named in one sentence.
  `web/src/lib/edi.ts` holds the two sentences, `web/src/components/EdiViews.tsx` the table.
- `tests/e2e/specs/gate-edi-reconciliation.spec.ts`: drops `price-variance`, reads the three
  pending lines, ships the order in the ERP section, reads `+$9.90` on the corner-post line and
  the partner sentence, filters to the differences and opens the document.

Gate: 1023 .NET tests, 303 Vitest tests, 65 full-mode Playwright flows (Chrome) and 45
preview-mode flows green; `scripts/audit.sh` PASS.

## After the public presentation: guided tour (2026-12-17, branch `web/preview-tour`)

Added

- A guided tour of the preview: eight stops from the home page to the What is real page, each
  with a spotlight on one element, a card that says what the stop shows and what to try, and the
  Real/Simulated/Concept class of its screen. A "Take the tour" link in the header and one in the
  home hero start it; Next, Back, Skip, Esc, the arrow keys within the rail and an "All stops"
  list move through it; the open stop is in the URL
  (`#/?tour=welcome`), so every stop deep-links. The rail docks at the right, or along the bottom
  on tablets and phones, and the page keeps clear of it. Preview builds only; the rail loads as a
  separate chunk when a stop opens (`web/src/tour/`, `docs/DECISIONS.md` "Guided tour").
- `tests/e2e/preview/tour.spec.ts`: walks every stop on one origin with the viewer's own clicks,
  checks that the rules runtime is not requested before the configurator, opens a stop from
  elsewhere and by deep link, checks the spotlight holds still under reduced motion, runs the
  accessibility and tablet checks with the rail open in both themes, and runs again in the phone
  project.
- `web/src/tour/tour.test.tsx`: the stops against `screens.ts`, the rail's navigation, hints,
  closing and dimming; the preview app test opens the tour from the header, the full-mode layout
  test shows none.

Changed

- Sign-in and checkout keep an open tour across their redirects; without one, nothing changes.
- The EDI playground's sample picker is capped at 22 rem: its titles widened the page to 708 px
  on a 412 px phone (`docs/DECISIONS.md`).
- `web/src/index.css` pads the body by the rail's reported size while a tour is open; the
  configurator's sticky summary bar sits above the bottom sheet.

Checks

- `./test.sh --e2e-preview`: 995 .NET tests, lint with zero warnings, format, typecheck, 292
  Vitest tests, and 45 of 45 preview-mode Playwright tests after `scripts/build-preview.sh`. The
  first run on this branch failed one reset-timing test at 5840 ms with a load average of 5.2
  (no .NET code changed; `docs/KNOWN_GAPS.md`); the re-run on a quieter machine passed everything.

## After the palette: public presentation (2026-12-16, branches `docs/first-screen-and-links` and `web/social-card`)

Added

- README first screen: a link row and the configurator screenshot; a "More from the same author" section; `SECURITY.md` at the root.
- GitHub: topics, the homepage field, private vulnerability reporting and a Release for the `v1.0-demo` tag (settings, not files).
- `web/index.html`: a description meta tag, Open Graph tags and a Twitter card tag; `web/public/og-image.png` (1200x630, a crop of the home screenshot) is the card image, served from the live preview and precached by the service worker like every other public file.

Checks

- `scripts/audit.sh --no-tests`: all checks PASS for the docs branch; no test, count or code changed there.
- Social-card branch: 272 Vitest, 35/35 preview-mode Playwright, `scripts/audit.sh` all PASS; the built `web/dist/index.html` carries nine `og:` tags and `web/dist/sw.js` precaches `og-image.png`.

## After Customer Solutions: palette, second pass (2026-12-13, branch `brand-light-chrome`)

Changed

- The light theme's header is white with navy text, a red wordmark, a red underline on the current
  navigation link and a border below; the page is white; the footer stays navy. The dark theme
  keeps its navy header, now with a white wordmark, the same border and underline, and the
  focus-colour ring on the theme switch. Brandon found the navy header did not match the
  brand the palette is modeled on (`docs/DECISIONS.md`, "Palette, second pass"). Three CSS files
  changed: the tokens, the layout and the theme switch.
- All twelve screenshots in `docs/screenshots` re-captured.

Checks

- `./test.sh --web-only`: lint with zero warnings, format, typecheck, 272 Vitest tests.
- Full-mode Playwright: 64 of 64 twice, Chrome, against the running stack; the contrast checks ran
  on every page in both themes.
- Screenshots: all twelve re-captured by `npm --prefix tests/e2e run screenshots`.
- Preview Playwright: 35 of 35 twice after `scripts/build-preview.sh`, with the 995 .NET
  tests and the Vitest suite run again by `./test.sh --e2e-preview`.

## After the palette: Customer Solutions surfaces (2026-12-13, branch `customer-solutions`)

Three lanes built at once and merged as one change: production support, the configurator as a CPQ
workbench, and the e-commerce surfaces. Web only; no API, contract or dependency change.

Added

- `ErrorPanel`: every failed request on every page shows the problem's title and detail, the trace
  id and a "Copy trace id" button, so a dealer can quote the id and a support rep can find the log
  line. `ConfirmDialog`: a themed native dialog replaces `window.confirm` on "Reset demo" ("Reset
  the demo?", "Yes, reset").
- Order page: a timeline stepper above the table, built from the order's timeline, with done,
  current, retried and failed nodes and a one-line summary such as "Confirmed by the ERP after 1
  retry".
- Ops console: overview tiles (outbox pending and failed, agent on or off, chaos on or off) that
  link to their sections; three chaos presets ("Preset: ERP slow", "Preset: ERP down", "Preset: lose
  the ERP response") that send explicit values through the existing chaos route and refill the raw
  form; a chaos-active banner ("Chaos on: ...") with the one "Clear chaos" button.
- Configurator: a two-column sticky workbench (options and tables left; door drawing and an "Order
  summary" card with total, lead time, quantity and "Add to cart" right; a sticky bottom bar under
  768 px that reserves its own height). The door is drawn from a pure geometry model
  (`doorModel.ts`): a perspective leaf that swings open and closed from an "Open door" toggle over
  450 ms (one jump under reduced motion), hinge knuckles, handle and deadbolt, finish fills, a
  "20 MIN" fire plate. Each violation has a "Fix" button that moves focus to the control. An
  exploded bill-of-materials drawing highlights the part of the focused or hovered BOM row with a
  "Part: SKU" caption.
- Cart: inline checkout validation ("Enter a PO number." with a live "n of 20 characters" counter,
  server field errors beside their fields), two columns from 1024 px with a sticky "Order summary",
  a "Stale price" chip per stale line and a "Reprice now" button whose status line says whether the
  ERP answered.
- Catalog: a drawn glyph per category, a result count, "Clear filters", an empty state with a next
  action and text-free skeleton cards while loading.
- Home: a hero with "Configure a door" and "Browse products", a five-step "Order flow" strip that
  ends in "ERP (simulated)", and one "System status" row for Api health and the demo settings.
- Vitest for every new component and behaviour; three Playwright specs (`gate-support-lane`,
  `gate-configurator-lane`, `gate-commerce-lane`).

Changed

- The home card links read "See the catalog", "Open the door builder" and "Review your cart"; the
  catalog page counter no longer repeats the total; the configurator's Sizes and Bill of materials
  sit in open `details` elements; the drawing uses the surface and text tokens in both themes, so
  the `--color-preview-bg` token is gone.
- `docs/DEMO_SCRIPT.md`: beat 1 opens the door, beat 3 uses the presets and the banner, the reset
  step names the dialog; the numbers table carries the new counts. README duty rows updated.

Fixed

- "Clear filters" on the catalog was undone by the debounced search text still waiting out its
  delay.

Checks

- `./test.sh --web-only`: lint with zero warnings, format, typecheck, 272 Vitest tests.
- Full-mode Playwright: 64 of 64 twice, Chrome, against the running stack, including the three new
  lane specs and the contrast checks on every page in both themes.
- Screenshots: all twelve re-captured by `npm --prefix tests/e2e run screenshots`.
- Preview Playwright: 35 of 35 twice after `scripts/build-preview.sh`, with the 995 .NET tests
  and the Vitest suite run again by `./test.sh --e2e-preview`.
- Review: three lane reviewers and one adversarial verifier; 13 findings, all confirmed, all
  applied before the gate (`docs/DECISIONS.md`, "Customer Solutions surfaces").

## After the theme switch: brand palette (2026-12-13, branch `brand-palette`)

Changed

- The colour tokens: navy header, footer and pressed chips, red primary buttons and badges, white
  surfaces on a cool off-white page, near-black text, with a matching dark palette. The values are
  modeled on a real brand at Brandon's direction; the company is not named (`docs/DECISIONS.md`,
  "Palette"). The status colours are unchanged.
- Primary buttons, link buttons and the pressed catalog chip take `--color-brand-strong`; the footer
  takes `--color-brand`; the sun's glow takes the warning amber.
- CLAUDE.md's data rules carry the waiver for colours and the one browser visit that read them.
- All twelve screenshots in `docs/screenshots` re-captured.
- `docs/DECISIONS.md` "Palette (after the theme switch)"; `docs/KNOWN_GAPS.md` focus-ring and
  screenshot bullets updated.

Checks

- `./test.sh --web-only`: lint with zero warnings, format, typecheck, 211 Vitest tests.
- Full-mode Playwright: 54 of 54 twice on the final stylesheet (and twice before the review
  fixes), Chrome, against the running stack; the contrast checks ran on every page in both themes.
- Screenshots: all twelve re-captured by `npm --prefix tests/e2e run screenshots`.
- Preview Playwright: 35 of 35 twice after `scripts/build-preview.sh`, with the 995 .NET tests and
  the Vitest suite run again by `./test.sh --e2e-preview`.

## After the dark theme: sun/moon switch (2026-12-12, branch `theme-button`)

Added

- A sun/moon switch in the header (`role="switch"`, named "Dark theme") with an inline icon that
  morphs between the two themes.
- Vitest tests for the switch and for `useEffectiveTheme`; Playwright tests for the switch in the
  full stack and in the preview, under a light and under a dark system scheme.

Changed

- The switch replaces the Theme select (System, Light, Dark). Following the operating system is the
  default until the first click; there is no control to return to it.
- `theme.ts` gains `useEffectiveTheme` and loses `useThemePreference`; `startThemeSync` now also
  notifies the hook on a scheme change, so the switch re-renders when the system flips.
- README, demo script, architecture, decisions and known gaps describe the switch.

Checks

- `./test.sh --web-only`: lint with zero warnings, format, typecheck, 211 Vitest tests (206 before).
- Full-mode Playwright: 54 of 54 twice (53 before), Chrome, against the running stack.
- Preview Playwright: 35 of 35 twice (34 before) after `scripts/build-preview.sh`, with the 995 .NET
  tests and the Vitest suite run again by `./test.sh --e2e-preview`.

## After M5: dark theme (2026-12-12, branch `dark-theme`)

Added

- A dark theme for the storefront, the ops console and the browser-only preview. It follows the
  operating system's colour scheme by default.
- A **Theme** control (System, Light, Dark) in the header after the session area:
  `web/src/app/theme.ts` (preference, effective theme, `<html data-theme>`, media-query sync, the
  `useThemePreference` hook) and `ThemeToggle.tsx`. The choice is kept in `localStorage` under
  `northwoods-theme`.
- Vitest tests for the theme module, the control and its place in the header; Playwright dark
  variants of both accessibility specs and a theme-control test in each.
- `docs/screenshots/configurator-dark.png`, captured by `capture.spec.ts`.
- `docs/DECISIONS.md` "Dark theme (after M5)", `docs/KNOWN_GAPS.md` "After the dark theme".

Changed

- Stylesheet colours are CSS custom properties with a light and a dark value; near-identical light
  shades were merged into one token each and the light look is kept.
- README quick start, screenshots table, `docs/DEMO_SCRIPT.md` (pre-flight item, track F) and
  `docs/ARCHITECTURE.md` (cross-cutting concerns) describe the theme.

Checks

- `./test.sh --web-only`: lint with zero warnings, format, typecheck, 206 Vitest tests (196 before).
- Full-mode Playwright 53/53 twice (41 before: 12 new dark-theme page checks and the theme-control
  test), each run under four minutes, including every page's WCAG contrast check in the dark theme.
- Preview Playwright 34/34 twice against a fresh `scripts/build-preview.sh` build (22 before), with
  the .NET suite (995) and the web suite run again by `./test.sh --e2e-preview`.
- `npm --prefix tests/e2e run screenshots` 2/2; `docs/screenshots/configurator-dark.png` added, the
  eleven light pictures kept as they were.
- Review of the diff by one reviewer: seven findings (two about the docs, five nits), all applied:
  screenshot count, the ERP tag border kept dark amber, two unused tokens removed, storage writes
  guarded so a full or read-only `localStorage` cannot stop the theme from applying, wording.
- `scripts/audit.sh` on the clean tree: all six checks PASS (tests, clean tree, gitleaks, banned
  terms, work markers, demo-class labels).

## M5: Demo polish (2026-12-11, branch `m5-polish`, tag `v1.0-demo`)

Added

- `docs/DEMO_SCRIPT.md`: a three-minute track in five beats and an eight-minute track with six
  additions, exact clicks as worded on screen, a talk track and a recovery step per beat, reset
  and recovery, the pre-flight checklist, measured numbers; `tests/e2e/specs/demo-track.spec.ts`
  exercises its five beats and asserts their outcomes.
- `docs/ARCHITECTURE.md` (system-context diagram, components, request flows, cross-cutting
  concerns, modes, tables, layout), `docs/SECURITY.md` (posture, boundaries, auth as built, request
  protection, threat table, known weaknesses), `docs/AZURE_MAPPING.md` (component to service,
  what stays, order of work), the study guide in `docs/PLATFORM_NOTES.md`.
- ADR-0001 to ADR-0006 finalized as accepted with a "Finalized in M5" section each.
- Accessibility and tablet pass: `tests/e2e/support/a11y.ts` and the specs
  `gate-accessibility.spec.ts` (full mode, 15 tests) and `preview/accessibility.spec.ts` (13
  tests); textareas get the control height and focus ring, tables scroll inside themselves up to
  1024 px, long tokens wrap.
- `docs/screenshots/` (11 pictures) captured by `npm --prefix tests/e2e run screenshots`
  (`tests/e2e/screenshots/capture.spec.ts`, `playwright.screenshots.config.ts`).
- README rewrite: sixty-second overview, architecture diagram, duty-to-evidence table, quick
  start, screenshots, the Real/Simulated/Concept table, the document map.
- `docs/ONE_PAGER.md` with `docs/repo-qr.svg`; `web/scripts/write-qr.mjs` takes a file name.
- `docs/DECISIONS.md` "Polish (M5)", `docs/KNOWN_GAPS.md` "After M5", `CLAUDE.md` (the
  screenshots command), `docs/walkthrough/M3.md` (control-number sentence corrected).

Fixed after review (four reviewers and one verifier over the M5 diff; 15 findings confirmed, one
refuted, one about naming the author judged not a defect)

- The demo script no longer sends the presenter to the **EDI** navigation entry for the EDI
  documents page (that entry is the playground), names the fifth ERP order, three packs and the
  order total for the ship line after beats 1 to 4, turns the fire rating off before the sidelite
  step, quotes the replay's `step 0 of 7` first line and full finish sentence, describes the
  configurator's error state as it is, clears a down ERP from the chaos controls instead of a
  restart, and describes `demo-track.spec.ts` as asserting the beats' outcomes rather than every
  click.
- `docs/ARCHITECTURE.md` and `docs/AZURE_MAPPING.md` give the price cache key with its currency
  and the inventory cache its own key; the Lakeside job-name rule is stated for Web-source orders
  only, in the architecture and in ADR-0003.
- `tests/e2e/support/a11y.ts` compares the focused styles with the unfocused ones, so a static
  box-shadow or a permanent outline no longer counts as a focus ring; the keyboard-only flow
  reaches the search box by Tab and asserts the typed quantity and PO number on the cart and the
  order; the screenshot capture waits for the Dealer tokens table before it measures the clip
  below it and allows the long capture 180 s.
- The README's status sentence is re-flowed; the test-count row of the demo script points at the
  M5 walkthrough, which exists now.

Fixed at the gate

- `ApiFactory.ClearErpFaults()` closes the ERP read circuit breaker. The fresh-clone gate run failed
  the ten `ResumeAtEveryStepTests` twice: the deliberate cut-offs of one test stayed in the
  breaker's ten-second sampling window and, in the order xunit ran the class from that checkout,
  opened it during the next test's dispatch. The fixture now models a restarted host, which starts
  with a closed breaker; no production code changed, no test was weakened.

Gate (checked 2026-12-11 from a fresh clone at `f3c10f5` with `./setup.sh` run once; each line names
its evidence)

- [x] Fresh clone, `./setup.sh` once, network disabled: the demo script passes end to end. Cold
      start 26.2 s, warm start 12.0 s, resets 2970 and 1198 ms; `demo-track.spec.ts` 5/5 in both
      full-mode runs and 5/5 twice inside a loopback-only network namespace (`unshare -rn`,
      `example.com` unresolvable, Chrome `ERR_INTERNET_DISCONNECTED`). The radio-off run on site is
      on the pre-flight checklist.
- [ ] Lighthouse accessibility at or above 90: not measured by the tool (the package is outside the
      approved stack); `gate-accessibility.spec.ts` 15/15 and `preview/accessibility.spec.ts` 13/13
      in its place; Brandon's run against the preview is the score of record.
- [x] No TODOs; deferred work in `docs/KNOWN_GAPS.md`. `scripts/audit.sh`: all six checks PASS on the
      clean clone.
- [x] All tests green. 995 .NET tests with no filter (three runs in the clone), 196 Vitest, lint with
      zero warnings, format and typecheck, e2e typecheck and format, full-mode Playwright 41/41 twice,
      preview Playwright 22/22 twice against a fresh build. Two earlier runs on the previous commit
      failed the resume tests (the fixture fix above); the first run on this commit failed one
      reset-timing test at 5334 ms and the re-run passed (`docs/KNOWN_GAPS.md`).
- [x] Tag `v1.0-demo` on the gate commit (local until the merge is pushed).

## M4: Agent lane (2026-12-11, branch `m4-agent`)

Added

- Contracts: storefront v0.6.0 (tag `agent`: `GET /agent/context`, `GET /agent/products`, `POST
  /agent/prices`, `GET /agent/cart`, `PUT /agent/cart/lines`, `GET /agent/orders`, `GET
  /agent/orders/{webOrderNumber}`, `GET /agent/status`; ops routes `GET`/`PUT /ops/agent/settings`,
  `GET /ops/agent/audit`, `GET /ops/agent/tokens`, `GET /ops/agent/replay-tasks`, `POST
  /ops/agent/replay`; the `X-Agent-Channel` header; the shared `TooManyRequests` and
  `AgentUnavailable` responses; `Cart` gains the required `agentPrepared` and `agentPreparedAt`; 17
  agent schemas and enums; the reset description covers the audit log, a running replay and the
  mark; the authentication text covers dealer tokens).
- Domain: three stocked products for the reorder story (`TRIMBD-1X4-WH`, `TRIMBD-1X4-GR`,
  `SEALANT-CLR`, nine prices, nine stock rows; the catalog goes from 61 to 64 products) and
  `StorefrontSettings.AgentToolsEnabled` (`agentToolsEnabled: true` in the seed).
- Api: the tool layer in `src/Api/Agent` (seven tools behind one gate: kill switch, customer scope,
  sliding-window rate limit, validation, one audit row per call), `set_cart_lines` with whole-request
  validation against a simulated cart and the caps `Agent:MaxLineQuantity` 500 and
  `Agent:MaxCartLines` 25, the agent-prepared mark on the cart (`CartEntity.AgentPreparedAt`; cleared
  by a manual change, by submit and by reset; a submitted marked cart is `Source = Agent`), the
  `AgentAudit` table and the `M4Agent` migration, per-dealer demo tokens (HMAC-SHA256 of the customer
  id keyed by the admin token, derived on request, constant-time match, the customer's first buyer as
  principal, scoped to `/api/v1/agent` by `DealerTokenScopeMiddleware`), the ops agent routes
  (settings with the kill switch and the WebMCP flag, audit log with filters, tokens, replay tasks,
  replay start with 409 while one runs), the seeded Hometown history order `W-000990` (explicit id
  `-1`, so the first live order is still `W-000001`), the eval catalog and runner, the background
  replay runner (channel `replay`, cancelled by reset) and the `evals replay [taskId]` command mode
  (temporary database, exit codes 0, 1, 2). Reset also clears the audit log, cancels a replay, drops
  the marks and resets the limiter; `counts.agentAudit`.
- McpServer: `StorefrontTools` (the seven tools over the agent routes with the dealer token and
  `X-Agent-Channel: mcp`; six read-only, `set_cart_lines` consequential, no submit tool; every
  problem becomes an `isError` result) and the stdio host (`API_URL`, `DEALER_TOKEN`, logs to standard
  error, exit 2 without the environment).
- Evals: ten authored transcripts in `evals/tasks/*.json` (`reorder-swap-double` is gate 1;
  `over-cap-rejected`, `cross-customer-denied` and `configurable-refused` end in a refusal) and
  `evals/README.md`.
- Web: the three WebMCP tools registered with `document.modelContext.registerTool` and an abort
  signal when the operator's flag and the kill switch are on and a buyer is signed in; the
  agent-prepared banner and the "Replay" badge with the step count on the cart page; source `Agent`
  on the order page and list; the Agent section of the ops console (switches, replay tasks, dealer
  tokens, audit log); the agent lane table on "What is real" (Real and Simulated in the full build,
  Concept in the preview).
- Scripts: `agent-replay.sh`; `dev.sh` prints the dealer tokens and an MCP client configuration from
  the ops route once the stack is healthy; `.env.example` documents `DEALER_TOKEN`.
- Tests: `tests/Api.IntegrationTests/Agent` (tool routes, the gate items, ops routes, replay, dealer
  tokens, the ten eval tasks as a theory, the MCP server in process over pipes),
  `Orders/SeededHistoryOrderTests`, `Domain.Tests/Seed/CatalogSeedTests`; 19 new Vitest tests;
  Playwright `gate-agent.spec.ts` with a fake model context.
- Docs: `docs/walkthrough/M4.md`, `docs/AGENT_SAFETY.md`, `docs/ADR/0008-no-submit-tool.md`,
  `DECISIONS.md` ("Agent (M4)"), `KNOWN_GAPS.md` ("After M4"), `RUNBOOK.md` (three agent entries),
  `PLATFORM_NOTES.md` (rows 1 and 2 re-confirmed), `PREVIEW_MODE.md`, README status, agent lane
  section and table rows, `CLAUDE.md` commands.

Fixed after review (four reviewers over the whole branch, 15 findings raised, all confirmed by the
verifier; three were the same defect)

- Api: the startup banner no longer prints the dealer tokens (`dev.sh` keeps the Api's output in
  `.run/logs/api.log`, so they would have been written to disk); a dealer token reaches only
  `/api/v1/agent` (`token_scope: agent` claim and `DealerTokenScopeMiddleware`): the storefront cart,
  `POST /api/v1/orders` and the ops routes answer 403, so the "no submit" guarantee holds for the
  credential and not only for the tool surface; a request of updates and removes is not held to the
  line cap (the error had been keyed on `changes[-1]`); a cancelled call is audited as `error`.
- Contract: `Cart.agentPrepared` is required, as the Api always sends it; the authentication text and
  the tokens route say the tokens reach only the agent routes; `schema.d.ts` regenerated; the
  preview's cart presenter sends `agentPrepared: false`.
- Web: the WebMCP hook polls the settings only while a buyer is signed in, as it already did the
  status, and its tool calls no longer leave RTK cache subscriptions behind.
- Tests: the agent gate spec restores both switches and resets after every test; the storefront-side
  checks in the agent tests read the cart through the buyer's session (a non-emptying sign-in
  helper), since a dealer token no longer reaches the storefront routes; new tests for the
  update-only cap case and for the token's route scope.
- Docs: the stale statements the consistency reviewer listed (README status and rows, the
  pre-warmed cache counts and the M0 bullets in `KNOWN_GAPS.md`, `McpServer`, the product count and
  the dealer tokens in `DECISIONS.md`, rows 1 and 2 of `PLATFORM_NOTES.md`, `RUNBOOK.md`,
  `PREVIEW_MODE.md`) are fixed in this milestone's docs; the ADR for the missing submit tool is
  0008, since 0005 is preview mode.

Gate (checked 2026-12-11 after the review fixes; each line names its evidence)

- [x] From an MCP client, the Hometown reorder story leaves the cart with the expected lines and
      contract prices, nothing submitted, every call audited.
      `McpServerTests.Task_one_over_MCP_prepares_the_cart_submits_nothing_and_leaves_one_ok_mcp_audit_row_per_call`,
      `EvalReplayTests` (`reorder-swap-double`), `AgentReplayTests`, `gate-agent.spec.ts`.
- [x] Another customer's order: 403 and an audit entry.
      `AgentGateTests.Another_customers_order_gets_403_and_a_denied_audit_row_naming_the_caller`,
      `McpServerTests.Another_customers_order_comes_back_as_a_403_error_result`, `DealerTokenTests`,
      the task `cross-customer-denied`.
- [x] A quantity above the cap is rejected with a reason. The three cap tests in `AgentGateTests`,
      `McpServerTests.A_rejected_change_comes_back_as_an_error_result_not_an_exception_and_leaves_the_cart_alone`,
      the task `over-cap-rejected`.
- [x] Kill switch off: disabled errors and the WebMCP tools unregistered.
      `AgentGateTests.With_the_kill_switch_off_every_tool_answers_503_and_is_audited_as_disabled_while_status_still_answers`,
      `McpServerTests.With_the_kill_switch_off_a_tool_call_comes_back_as_an_error_result_with_the_disabled_text`,
      `AgentReplayTests.A_replay_with_the_kill_switch_off_is_audited_as_disabled`, `webmcp.test.tsx`,
      `gate-agent.spec.ts`.
- [x] Replay eval suite 10 of 10 in CI. `EvalReplayTests`; `evals replay` by hand against the running
      mock printed "10 of 10 tasks passed.".
- [x] All tests green. 995 .NET tests with no filter, 196 Vitest, lint with zero warnings, format and
      typecheck, e2e typecheck and format, full-mode Playwright 21/21 in two consecutive runs after
      the review fixes, preview Playwright 9/9 against a fresh build.

## M3: EDI lane (2026-12-11, branch `m3-edi`)

Added

- Contracts: storefront v0.5.0 (`POST /internal/erp-events` with the `X-Erp-Events-Secret`
  scheme; `GET /edi/partners`, `GET /edi/fixtures`, `POST /edi/playground`; ops routes for the EDI
  documents, one document, the variance report, the inbox drop and the ERP ship; `Order` gains
  `partnerId`, `shipment` and `invoice`; the ERP snapshot order gains `shipment`; 29 EDI schemas
  and enums) and mockerp v0.4.0 (`POST /_events/ship/{orderNo}`, `ConfirmedOrder.shipment`, the
  ship and invoice events posted to the Api). A bare colon in the M2 504 description had made the
  mock contract invalid YAML; it is quoted.
- `src/Edi` (new, no dependencies): X12 004010 segment reader (`ReadDelimiters` from the ISA's
  fixed positions, `Split` as the one-pass core loop), interchange parser and envelope validator with AK codes,
  850 reader, 997/855/856/810 writers, partner profiles with item cross-reference and unit map
  (rename or `{ uom, factor }` conversion), the mapper with the per-partner price-variance policy
  and signed dollar impact, the inbound pipeline, the playground shapes, certification scenarios
  derived from a profile, and `Sscc18` (`Build`, `IsValid`, the GS1 mod-10 `CheckDigit`).
- `edi/`: the synthetic partner `BIGBOX` (profile and cross-reference), seven 850 fixtures and
  fifteen golden acknowledgments and documents.
- Domain and Domain.Wasm: `SeedContractPrices` over the seeded price book, `PreviewEdi` with the
  exports `ParseInterchange` and `BuildAcknowledgments`.
- Api: the inbox watcher (`edi/inbox/{partner}`, `processed/`, `failed/`), the inbound processor
  (997, duplicate check, mapping, the one order chain with `source: EDI`, 855, variance rows), the
  ERP event handler (ship and invoice to order status and timeline, SSCC-18 per pack, 856 and 810),
  control-number and SSCC sequences per partner, the document store with outbox files written after
  commit, the ops EDI routes and the ship route, the internal events route behind the shared secret
  generated by `dev.sh` (anti-forgery exempt), the variance report over `reports/edi_price_variance.sql`, and
  the `edi certify <partner>` mode (temporary database and EDI root, exit codes 0, 1, 2). New tables
  `EdiDocuments`, `EdiLineVariances`, `EdiControlNumbers`, `EdiSsccSerials`; shipment, invoice and
  partner columns on orders (migration `M3Edi`).
- MockErp: `POST /_events/ship/{orderNo}` ships and invoices a confirmed order and posts both events
  to the Api; a refused `shipped` event rolls the shipment back (502), a refused `invoiced` event
  leaves the shipment standing and the next call resends only the invoice; chaos applies to the
  route like `execute`.
- Web: EDI playground (`/edi/playground`, Real in both modes; the preview bundles `edi/` and calls
  the Wasm export), EDI documents (`/ops/edi`: filters, drop a fixture, variance report), EDI
  document (`/ops/edi/:id`: raw and parsed side by side, envelope, purchase order, mapping, errors,
  related documents), the ship button and EDI link on the ops console, the source, shipment and
  invoice on the order page, the EDI lane table on "What is real", EDI in the nav.
- Scripts: `dev.sh` generates `ERP_EVENTS_SECRET`, exports `EDI_ROOT`, creates the inbox and
  outbox folders and passes `API_URL` to the mock; `.env.example` documents both variables.
- Tests: `tests/Edi.Tests` (new); `tests/Api.IntegrationTests/Edi` (routes, inbox, watcher, variance
  policies with the test partners `LAKEPART` and `HOLDPART`, order lifecycle through ship and
  invoice, certify, playground parity), `MockErp/ShipEventsTests`; 36 new Vitest tests; Playwright
  `gate-edi-inbound`, `gate-edi-ship`, preview `edi-playground` and `edi-parity`.
- Docs: `docs/walkthrough/M3.md`, `DECISIONS.md` ("EDI (M3)"), `ADR/0006-hand-written-x12.md`
  (draft), `KNOWN_GAPS.md` ("After M3"), `RUNBOOK.md` (two EDI entries), `PLATFORM_NOTES.md` ("EDI
  lookups for M3"), `edi/partners/README.md`, README status, EDI lane section and table rows.

Fixed after review (five reviewers over the whole diff, 26 findings raised, 20 confirmed by the
skeptics, 19 fixed; the twentieth said the inbound browser spec could not pass and it passes)

- Edi: an 850 whose BEG01 is not `00` is acknowledged `RJ` and never ordered; a converted quantity
  that would not fit an `int` is rejected instead of throwing; the ISA's fixed width and a numeric
  ISA13 are enforced; a profile's qualifiers, ids and delimiters are checked so an outbound ISA is
  always 106 wide; the tolerance is compared on the exact percentage.
- Api: `edi certify` works in a temporary EDI root instead of the real outbox; a file the watcher
  handled but could not move is skipped, not re-read every second; a failure after the order chain
  committed marks the 850 `Failed` with the order linked and the duplicate check counts it; a
  repeated event rewrites a missing outbox file; the inbox drop writes a unique `.part` name and
  answers 409 on a name collision (now in the contract); `carrierName` is required as the contract
  says; an invoice in another currency than the order's is 400.
- MockErp: a refused `invoiced` event no longer rolls back a shipment the Api already holds, the
  next ship call resends only the invoice, and `Unship` returns an invoice number only while it is
  the latest one.
- Web: Ops stays the active nav item on the EDI documents pages.
- Before the review, the first throwaway run had found a wrong segment count in two reader tests,
  a certification scenario whose converted line merged into the clean line's cart row, a report test
  that skipped itself once the query existed, an ambiguous order-page locator in the inbound spec
  and a wrong fixtures path in the preview parity spec; all fixed.

Changed at the gate

- Brandon waived the hand-written rule for M3 on 2026-12-11, as for M1: `SegmentReader.Split`,
  `Sscc18.CheckDigit` and `reports/edi_price_variance.sql` had been committed as stubs with
  failing tests at stop one and were written by the tool against those tests (`docs/DECISIONS.md`,
  `docs/KNOWN_GAPS.md`, ADR-0006). The trait `DependsOn=HandWritten`, the Playwright title prefix
  `[hand-written]` and the `--no-hand-written` flags of `test.sh` and `scripts/audit.sh` were
  removed: no later milestone has a hand-written zone.
- A review of the three bodies (two reviewers, two skeptics) raised four nits and confirmed one:
  the report's join to `EdiDocuments` selected nothing, so it is gone; PO line numbers (PO101, an
  alphanumeric id) are ordered by length and then text in the report and its running sum, so line
  2 sorts before line 10.
- The ISA fixed-width check from the review had been lost when the stop-one throwaway was
  reverted with a whole-file checkout; the committed `IsaWidthTests` caught it in the audit and
  it was committed again.

Gate (checked 2026-12-11 after the waiver; each line names its evidence)

- [x] Golden-file tests for 997 and 855 per fixture and 856 and 810 for a shipped order, normalised.
      `Edi.Tests/Pipeline/FixtureGoldenTests` (through `FixtureSegments` and through
      `SegmentReader`), `ShipNotice856WriterTests`, `Invoice810WriterTests`,
      `PlaygroundParityTests` (7/7).
- [x] Wrong SE count or control numbers give a rejecting 997 and no order.
      `EnvelopeValidatorTests`, `InboxProcessingTests`, the malformed-envelope scenario.
- [x] Duplicate PO: no second order, flagged in ops. `InboxProcessingTests`,
      `gate-edi-inbound.spec.ts`.
- [x] Variance beyond tolerance follows the profile, shows on the 855 and in the report with the
      dollar impact. `PurchaseOrderMapperTests`, `Ack855WriterTests`, `VariancePolicyTests` and
      `EdiOrderLifecycleTests`, `gate-edi-inbound.spec.ts` (`+$56.40`).
- [x] A second partner passes `edi certify` with no C# change. `CertifyTests` for `BIGBOX` and
      `LAKEPART` (2/2).
- [x] SSCC-18 check digit matches the published GS1 examples. `Sscc18Tests`; the reviewer
      recomputed the three examples by hand.
- [x] The parser passes the non-default-delimiter fixture. `SegmentReaderTests`,
      `FixtureGoldenTests`, the certification scenario.
- [x] Preview playground output equals the Api's for every fixture. `PreviewEdiTests`,
      `PlaygroundParityTests` and `preview/edi-parity.spec.ts` against the same goldens.
- [x] All tests green. 895 .NET tests with no filter, 177 Vitest, lint with zero warnings, format
      and typecheck, e2e typecheck and format, full-mode Playwright 18/18 in two consecutive runs,
      preview Playwright 9/9 against a fresh build.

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
