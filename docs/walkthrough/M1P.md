# Milestone 1P walkthrough: public preview (browser only)

Branch `m1p-preview`, merged to `main` and published on 2026-12-11. Live preview:
https://northwoodscode.github.io/dealer-quote-to-order/ (also in `docs/preview-qr.svg`). Gate
complete except the Lighthouse scores, which Brandon records by hand.

The storefront built to run entirely in the browser and published to GitHub Pages, so a phone or
tablet can open it with no install and no server. Browsing, configuring, pricing, the cart and
order submission all work; the ERP, the order queue and the agent tools are simulated or absent,
and every page says so. The contract between the pieces is `docs/PREVIEW_MODE.md`; the decision is
ADR-0005.

## Files added or changed

At the gate run: 93 files changed, about 7,450 lines added and 40 removed, in 34 commits on top of
`m1-spine`. By area:

- `src/Domain.Wasm/`: the WebAssembly project and `PreviewExports`; `src/Domain/Preview/`:
  `PreviewFunctions` and the source-generated JSON context; `tests/Domain.Tests/Preview/`.
- `contracts/storefront.openapi.yaml` v0.3.0: the `simulated` price source.
- `web/src/backend/`: the `Backend` seam, `httpBackend`, and `local/` modules (settings, session,
  catalog, cart, orders, configurator, pricing); `web/src/preview/wasm.ts` (runtime loader);
  `web/public/sw.js` and `web/scripts/write-sw.mjs`; the banner, footer and "what is real" page.
- `scripts/publish-wasm.sh`, `scripts/build-preview.sh`; `test.sh --e2e-preview`.
- `tests/e2e/playwright.preview.config.ts` and `tests/e2e/preview/` (six specs and a support
  module); `tests/fixtures/preview-configurations.json` and its three consumers.
- `.github/workflows/pages.yml` and the `preview` job in `ci.yml`.
- Docs: ADR-0005, `PREVIEW_MODE.md`, `DECISIONS.md`, `KNOWN_GAPS.md`, `PLATFORM_NOTES.md`, this
  walkthrough, README, CLAUDE.md, CHANGELOG.

## How it works

**One seam.** `storefrontApi.ts` builds every request as before and hands it to `backend.request`.
`httpBackend` is the old `fetch`; the `local` backend answers from the seed JSON and
`localStorage`. The selection is a build-time constant, so a full build contains no local backend
code path that runs.

**Data access local, rules in C#.** The local backend does settings, sessions, search, paging,
inventory, cart storage and order storage itself. Anything that is a business rule (validating a
configuration, derived sizes, bill of materials, adders, contract prices and quantity breaks) goes
to `Domain.Wasm`, which is the same `Domain` project the Api uses. `loadPreviewRuntime()` imports
`_framework/dotnet.js` only when a handler needs it. Browsing signed out and opening the cart never
fetch the runtime; the first per-customer price (the catalog or a product page after sign-in) or
the configurator loads it once, and the service worker keeps it from then on.

**Hash router and base path.** Preview uses `createHashRouter`, so
`/dealer-quote-to-order/#/orders/P-000001` reloads on a static host with no rewrite rule. Vite's
`base` comes from `VITE_BASE_PATH`.

**Service worker.** `sw.js` precaches the shell, seed and assets with a list written after the
build, serves same-origin `GET` cache-first, falls back to the cached `index.html` for navigations
and caches `_framework/*` on first use, with `Vary` ignored on lookups (`vite preview` answers
`Vary: Origin`, which made the script and stylesheet miss the cache offline). The first offline
reload after one online visit renders the shell.

**Honest labels.** A banner on every page, a footer with the build, a `Simulated` label on the
sign-in picker and on order submission, and `/what-is-real` listing each screen's class.

**Publishing.** `pages.yml` runs on push to `main` for every path the preview build reads (the
web app, the Domain and Wasm projects, the scripts, the contract, the fixtures, the toolchain pins
and the workflow itself), or by hand; it builds with `VITE_BASE_PATH=/<repository-name>/` and
deploys `web/dist`.

## Five hard questions

1. **Why run the real C# rules in the browser instead of rewriting them in TypeScript?** Two
   implementations of twenty-five rules drift. One implementation compiled twice cannot, and the
   twenty shared configurations compared in three places catch any difference in the shell around
   it.
2. **What does the preview not prove?** The order chain, the LAKESIDE job-name extension, the
   outbox and the ERP calls do not run. It proves the rules and the storefront; the full version
   proves the pipeline. The preview says this on every page.
3. **Why a build-time seam rather than a service worker that fakes the Api?** The seam is visible
   in code, unit-testable and works on the very first load; a mocking worker is invisible,
   asynchronous to install and would make "nothing leaves your browser" harder to demonstrate.
4. **What happens offline, and on refresh deep in the app?** Hash routes make refresh a non-event;
   the service worker answers navigations with the cached shell. Orders live in `localStorage`, so
   they survive both.
5. **How big is it, and why?** The runtime is unoptimized because the build avoids the
   `wasm-tools` workload; the twenty files the preview serves total about 5.5 MiB uncompressed. It
   loads on the first call into the rules (a signed-in price or the configurator) and is cached
   after the first use.

## Shortcuts versus production

- **No order chain in the browser.** Production has one pipeline for every channel; the preview
  checks field lengths and stores the order.
- **State in `localStorage`.** One browser, no accounts, no sync.
- **No ahead-of-time compilation or trimming of the WebAssembly build.** Production would install
  the workload in CI and measure the saving.
- **Hand-written service worker.** Adequate for a static demo; a production storefront would
  version the cache with a library or a build plugin and handle update prompts.
- **Lighthouse by hand.** A production pipeline would budget scores in CI.

## Try it

```
scripts/build-preview.sh                 # publishes Domain.Wasm, then builds web/dist
npm --prefix web run preview:serve       # serves web/dist under the base path
```

Open http://localhost:4173/dealer-quote-to-order/ and follow the labels: choose **Sign in as…**,
pick **Hometown Buyer**, open **Configure a door**, add it to the cart, enter a PO, place the
order and see `P-000001` marked Simulated. Reload the order page; go offline and reload the home
page.

```
./test.sh --e2e-preview                  # Playwright preview suite against web/dist
```

Or open the published preview on a phone (scan `docs/preview-qr.svg`) and run the same suite
against it:

```
E2E_PREVIEW_URL=https://northwoodscode.github.io/dealer-quote-to-order/ npm --prefix tests/e2e run test:preview
```

## Gate evidence

- `./test.sh --e2e-preview` on 2026-12-11, one run, all green: 425 .NET tests (Domain and Api,
  including the 20-case fixture test and the three new preview test files), 114 Vitest tests, 6
  preview Playwright specs (`E2E_BROWSER_CHANNEL=chrome`, port 4181 because 4173 was taken).
- First real preview run found two defects the specs were written to catch: the preview server
  started without the base path (config fix) and the offline shell rendered blank because `vite
  preview` answers `Vary: Origin` and the precached script and stylesheet missed the cache
  (`ignoreVary`, `docs/PLATFORM_NOTES.md`). A third finding was a planned-check deviation: the
  signed-in catalog loads the runtime for per-customer prices (`docs/KNOWN_GAPS.md`).
- Build: `web/dist` 5.92 MiB; `_framework` 5.43 MiB in 20 files (17 `.wasm`, 5.07 MiB); the
  shell (`index.html`, assets, `sw.js`, favicon) 498 KiB. Unoptimized, see Shortcuts.
- Review: four read-only reviewers (local-backend parity, rules and WebAssembly, infrastructure,
  labels and docs), each finding verified by a skeptic; 17 confirmed, none blocking; 16 fixed in
  the commits after `bbfb442` and one recorded (a deploy while a tab is open). Four independent
  verifiers then confirmed each fix.
- `scripts/audit.sh` with tests before the publish: all six checks pass, banned terms on the
  filled list.
- Published on 2026-12-11: repository `NorthwoodsCode/dealer-quote-to-order` (public). The first
  `pages.yml` run failed at `configure-pages` (404: Pages not enabled); Pages was then enabled with
  the GitHub Actions source on Brandon's say-so. Run 48821519158 deployed `2374109` (deploy job
  53 s, artifact 2.2 MiB compressed) and run 48824708381 deployed `97d3d27`; the footer shows the
  deployed commit. CI runs 48820779932 and 48824708411 green; the first CI run, on `6d8516d`,
  failed one Api test that depended on test order, fixed in `2374109`.
- Live gate run against https://northwoodscode.github.io/dealer-quote-to-order/ (`E2E_PREVIEW_URL`): the
  six specs green at the desktop size on the first deploy; the phone-profile run of the order flow
  then failed on the cart page. The cart table's visually hidden "Actions" heading is absolutely
  positioned and escaped the table's scroll area, widening the page to 504 px at a 412 px
  viewport; mobile Chrome grew the layout viewport and the tap on "Place order" hit the form.
  Fixed in `97d3d27` (the table is a positioned scroll container at narrow widths), with the
  `phone` project added in `ff130c8`; after the redeploy all seven tests pass live (25.8 s), and
  the full local gate after the fix is 425 .NET tests, 114 Vitest tests and 7 preview tests green.
- Still Brandon's: the Lighthouse scores (`docs/KNOWN_GAPS.md`) and a look on a real phone.
