# Milestone 1P walkthrough: public preview (browser only)

Branch `m1p-preview`. Draft: written alongside the build, gate evidence to be filled at the gate.

The storefront built to run entirely in the browser and published to GitHub Pages, so a phone or
tablet can open it with no install and no server. Browsing, configuring, pricing, the cart and
order submission all work; the ERP, the order queue and the agent tools are simulated or absent,
and every page says so. The contract between the pieces is `docs/PREVIEW_MODE.md`; the decision is
ADR-0005.

## Files added or changed

To be counted from `git diff --stat m1-spine..m1p-preview` at the gate. By area:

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

**Publishing.** `pages.yml` runs on push to `main` for the paths that change the preview, or by
hand; it builds with `VITE_BASE_PATH=/<repository-name>/` and deploys `web/dist`.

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

## Gate evidence

To be filled at the gate: test counts, the first green preview run, the build size, the offline
check, the live URL and the phone check.
