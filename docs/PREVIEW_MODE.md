# Preview mode (M1P)

The public preview is the storefront built to run entirely in the browser, published to GitHub
Pages for a phone or tablet. It does not replace full mode (Api, MockErp, web on one laptop). This
file is the contract between the pieces; `docs/walkthrough/M1P.md` tells the story.

## Build-time switches

| Variable | Values | Default | Effect |
|---|---|---|---|
| `VITE_BACKEND` | `http`, `local` | `http` | Which `Backend` the web app is built with |
| `VITE_BASE_PATH` | a path with slashes | `/` | Vite `base`; Pages uses `/<repository-name>/` |
| `VITE_COMMIT` | short commit hash | empty | Footer; empty shows "Local build" |
| `VITE_BUILD_DATE` | ISO date | empty | Footer |

`npm --prefix web run build` is full mode. `npm --prefix web run build:preview` is preview mode
(sets `VITE_BACKEND=local`). `scripts/build-preview.sh` publishes `Domain.Wasm`, copies its
`_framework` folder into `web/public/_framework` (git-ignored) and runs the preview build.
`npm --prefix web run preview:serve` serves `web/dist` under the base path for the preview tests.

## Backend seam (web)

`web/src/backend/Backend.ts` declares one interface:

```ts
export interface BackendResponse { status: number; body?: unknown }
export interface Backend {
  request(method: 'GET' | 'POST' | 'PATCH' | 'DELETE', path: string, body?: unknown): Promise<BackendResponse>
}
```

`path` is the contract path without a leading slash, exactly as RTK Query already builds it
(`api/v1/products?q=door`). The RTK Query `baseQuery` in `storefrontApi.ts` calls the selected
backend and maps `status >= 400` to an RTK error whose `data` is the problem body. Pages do not
change.

- `web/src/backend/httpBackend.ts`: `fetch` with credentials and the anti-forgery header. Today's
  behaviour, moved.
- `web/src/backend/local/`: one module per route group, all over the seed JSON imported from
  `src/Domain/Seed/*.json` through the Vite alias `@seed`. Cart, session and orders live in
  `localStorage` (`ndsp.session`, `ndsp.cart.<customerId>`, `ndsp.orders.<customerId>`,
  `ndsp.sequence`). Problem bodies have the same shape as the Api's (`type`, `title`, `status`,
  `detail`, `errors`, `traceId` = `"preview"`).
- Selection: `web/src/backend/index.ts` exports `backend` and `isPreview` from
  `import.meta.env.VITE_BACKEND === 'local'`.

What the local backend does itself (data access, not business rules): settings, session options
and sessions, product search and paging, product detail, inventory per warehouse, cart storage and
merge of unconfigured lines, order storage and numbering, order list and detail.

What it delegates to the C# rules in `Domain.Wasm` (business rules): configuration validation,
derived sizes, bill of materials, adders, configured price; contract prices and quantity breaks
for unconfigured lines. An unconfigured cart line keeps the `breaks` it was priced with, so a
quantity change on the cart page picks the matching break without the runtime; a configured line
goes back through the rules at the new quantity, as the Api reprices every line on every read.

Simulated in preview, and labelled so: the sign-in picker (page class `simulated`), the home
page's health and settings cards (page class `simulated`), prices and availability (the existing
"ERP: simulated" tag), checkout on the cart page and order submission (page class `simulated`; order
numbers `P-000001`, status `Submitted`, no ERP order number, one timeline event
`Simulated` with the text "Order kept in this browser; preview mode has no ERP"). The order chain
and its extension handler run only in full mode; the preview checks the PO number (1 to 20
characters), job name (at most 30) and notes (at most 500) and stores the order.

Prices carry `source: "simulated"` (storefront contract v0.3.0, approved by Brandon on
2026-12-10); the value lives in one constant on each side (`PreviewFunctions` and the local
pricing module).

## Domain.Wasm

`src/Domain.Wasm/DealerQuoteToOrder.Domain.Wasm.csproj` uses `Sdk="Microsoft.NET.Sdk.WebAssembly"`
and references `Domain`. It publishes without the `wasm-tools` workload (verified on
2026-12-10: the runtime pack comes from NuGet restore; the publish log says "Publishing without
optimizations"). `DealerQuoteToOrder.Domain` is a trimmer root and reflection-based JSON stays
enabled so the embedded seed loads unchanged.

Two exports, both JSON string in, JSON string out, in `PreviewExports` (`[JSExport]`), each a
one-line call into `DealerQuoteToOrder.Domain.Preview.PreviewFunctions`, which is plain C# tested
in `tests/Domain.Tests/Preview`:

```
ValidateConfiguration({ "model": "entry-door", "selections": {...}, "qty": 1,
                        "customerId": "HOMETOWN" | null, "asOf": "2026-12-10T00:00:00Z" })
  -> ConfigurationResult as the storefront contract defines it; "price" present only when
     customerId is given and the base product has a contract price for that customer.

PriceLines({ "customerId": "HOMETOWN", "asOf": "...",
             "lines": [{ "productId": "LAP-8-PINE", "uom": "EA", "qty": 7 }] })
  -> PricingResponse as the contract defines it (results with unitPrice, extendedPrice,
     listPrice, currency, source, asOf, breaks).
```

Errors come back as `{ "error": { "status": 400 | 404, "field": "...", "message": "..." } }`.
The JSON shapes are source-generated (`PreviewJsonContext`); `asOf` is an input so results are
deterministic.

## Loading the runtime in the browser

`web/src/preview/wasm.ts` exports `loadPreviewRuntime()`, which dynamically imports
`${BASE}_framework/dotnet.js`, calls `dotnet.create()`, then
`getAssemblyExports(getConfig().mainAssemblyName)` and returns
`{ validateConfiguration(json), priceLines(json) }`, cached after the first call. Only the local
configurator, pricing and cart modules call it, inside their handlers, so the runtime loads on the
first call into the rules: a per-customer price or a configuration check. Browsing the catalog
signed out and opening the cart never fetch `_framework/*` (changing the quantity of a configured
line on the cart page does, since that goes back through the rules); the catalog signed in prices
its page through the rules, so that visit loads the runtime once.

In preview builds the local backend also exposes `window.northwoodsPreview` with
`validate(selections, qty?, customerId?)` and `price(request)`. It exists for the parity test and
is documented as such.

## Router, base path, refresh, offline

- Preview uses `createHashRouter`; full mode keeps `createBrowserRouter`. Links are unchanged.
  Refreshing `/#/orders/P-000001` on Pages therefore needs no server rule.
- `web/public/sw.js` is a hand-written service worker, registered only in preview builds. After
  `vite build`, `web/scripts/write-sw.mjs` (Node, no dependencies) lists `dist/` and injects the
  precache array and a version into `dist/sw.js`. Strategy: precache the shell, seed and assets
  on install; cache-first for same-origin `GET`; navigations fall back to the cached `index.html`;
  `_framework/*` is cached on first use. Compressed twins (`.br`, `.gz`) are not precached. Cache
  lookups pass `ignoreVary`: `vite preview` answers `Vary: Origin`, and the `crossorigin` script
  and stylesheet requests in Vite's `index.html` do not match entries stored by `cache.addAll`
  when `Vary` is honoured, so the shell rendered blank offline.
- Banner on every page in preview, verbatim: "Preview: runs entirely in your browser. ERP, order
  queue and agent tools are simulated or absent. Full version: see README."
- The preview has no agent lane (M4): no agent routes, no WebMCP registration (the hook does
  nothing in preview), no replay and no seeded history order `W-000990`; its cart sends
  `agentPrepared: false`, and the "What is real" page lists the agent lane's parts as Concept
  there.
- Footer on every page: `Build <VITE_COMMIT> · <VITE_BUILD_DATE>`, or "Local build".
- `/what-is-real` lists every screen with its class (real, simulated, concept) for the mode the
  build is in; linked from the navigation in both modes.

## Shared test configurations

`tests/fixtures/preview-configurations.json` holds twenty configurations for `entry-door` (sixteen
for HOMETOWN at `qty` 1, two for LAKESIDE at `qty` 1 and 10, one for HOMETOWN at `qty` 25 and one
anonymous, which has no price), each with the expected `ConfigurationResult` recorded from the
Api. Comparison normalizes by dropping `price.asOf` and `price.source`. Three tests read it:

1. `tests/Api.IntegrationTests/Preview/SharedConfigurationTests.cs` posts each case to
   `/api/v1/configurator/entry-door/validate` as the Hometown buyer and compares.
2. `tests/Domain.Tests/Preview/PreviewFunctionsTests.cs` runs each case through
   `PreviewFunctions.ValidateConfiguration` and compares.
3. `tests/e2e/preview/parity.spec.ts` runs each case through `window.northwoodsPreview.validate`
   in the built preview and compares.

## Preview gate checks (Playwright, `tests/e2e/preview`)

Run with `./test.sh --e2e-preview` after `scripts/build-preview.sh`; the config
`tests/e2e/playwright.preview.config.ts` serves `web/dist` under `/dealer-quote-to-order/`. Against
the deployed preview, set `E2E_PREVIEW_URL` to the Pages URL
(https://northwoodscode.github.io/dealer-quote-to-order/) and run
`npm --prefix tests/e2e run test:preview`; no server is started.

- Sign in, configure, add to cart, submit, confirmation shows `P-000001`, all on one origin:
  a request listener fails the test on any request to another origin. This spec also runs in the
  `phone` project (Playwright's Pixel 7 profile, 412 px wide, touch), as does the guided tour's.
- `_framework/` is never requested while browsing `/#/products` signed out or opening the empty
  `/#/cart` after sign-in. The signed-in catalog loads it for per-customer prices; see
  `docs/KNOWN_GAPS.md`.
- A hard reload on `/#/orders/P-000001` renders the order.
- The banner text and the "Simulated" labels are present on the sign-in and order pages; no page
  text claims a live ERP.
- Offline: visit the home page, go offline (`context.setOffline(true)`), reload, the shell renders.
- Parity: the twenty shared configurations.
- The guided tour: every stop walked with the viewer's own clicks on one origin, with no
  `_framework/` request before the configurator; a stop opened from another page and by deep
  link; the spotlight still under reduced motion; the accessibility and tablet checks with the
  rail open in both themes. This spec also runs in the `phone` project.

## Deployment

`.github/workflows/pages.yml`: on push to `main` touching anything the preview build reads (`web/`,
`src/Domain/`, `src/Domain.Wasm/`, `src/Edi/` once M3 adds it, `scripts/`, `contracts/`,
`tests/fixtures/`, `global.json`, `.nvmrc`, the `Directory.*.props` files and the workflow itself),
and on manual dispatch. Steps: checkout, .NET and Node setup, locked restore,
publish `Domain.Wasm`, `npm ci`, preview build with `VITE_BASE_PATH=/<repository-name>/`,
`VITE_COMMIT` and `VITE_BUILD_DATE`, then configure-pages, upload-pages-artifact and deploy-pages
at the versions recorded in `docs/PLATFORM_NOTES.md`. The Pages source must be set to "GitHub
Actions" once, by hand. Nothing is pushed or deployed until Brandon's publish prompt.

## Analytics on the public preview

The public preview counts a pageview and successful simulated orders with Umami. The tracker is optional and outside the offline cache. No order numbers, customer information, notes, query strings or route fragments are sent. Automated visits are excluded. Run `node --test tests/analytics/analytics.test.mjs` from the repository root to check the tracker without a network connection.
