# Changelog

All notable changes to the Dealer Quote-to-Order POC. One section per milestone; the gate
checklist of each milestone is checked off here with the evidence.

## M1P: Public preview (in progress, branch `m1p-preview`)

Added

- Preview mode: the storefront built to run entirely in the browser (`VITE_BACKEND=local`) behind
  a backend seam, with a hash router, a hand-written service worker for offline use, and a banner,
  footer and what-is-real page that label everything simulated.
- `Domain.Wasm`: the Domain rules compiled to WebAssembly, called through two JSON exports;
  twenty shared configurations compared between the Api, the Domain and the built preview.
- Storefront contract v0.3.0: the `simulated` price source.
- `scripts/build-preview.sh`, `./test.sh --e2e-preview`, the Playwright preview suite in
  `tests/e2e/preview`, a `preview` CI job and the `pages.yml` deploy workflow.
- Docs: ADR-0005, `PREVIEW_MODE.md`, M1P decisions and gaps, walkthrough M1P (draft), README
  preview section.

Gate

- [ ] A phone-sized browser can complete sign in, configure, add to cart and submit against the
      published preview URL, with no request to another origin.
- [ ] The WebAssembly runtime is not fetched while browsing the catalog signed out or opening the
      cart. A signed-in catalog visit loads it for per-customer prices; the deviation from the
      planned check is in `docs/KNOWN_GAPS.md` for Brandon to confirm.
- [ ] Reloading a nested order URL renders the order.
- [ ] The banner and Simulated labels are present on the pages that need them, and nothing
      claims a live ERP.
- [ ] After one online visit, the shell renders offline.
- [ ] The twenty shared configurations give identical results in the Api, the Domain and the
      browser.
- [ ] The Pages workflow deploys from `main` and the URL, build size and Lighthouse scores are
      recorded in the walkthrough.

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
      parsed, every step run by hand); it is confirmed green at the first publish.
- [x] Reset returns the database to seed in under 5 s. Measured 181 ms through `./demo-reset.sh`;
      the integration test asserts both the reported and the wall-clock duration.
