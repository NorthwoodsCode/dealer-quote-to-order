# ADR-0005: A browser-only preview from the same code

Status: accepted (M5, 2026-12-11). Drafted in M1P (2026-12-10).

## Context

The storefront needs a public, free, always-available form that opens on a phone or tablet. The
full system (Api, SQLite, MockErp, outbox) needs servers, which GitHub Pages does not offer. The
preview must show the real configurator rules and the real pricing arithmetic, not a re-typed
copy that can drift, and it must say plainly what is simulated.

## Decision

Four parts, all in this repository:

1. **A build-time backend seam.** `web/src/backend/Backend.ts` declares one `request` method over
   contract paths. The RTK Query `baseQuery` calls whichever backend the build selected with
   `VITE_BACKEND`: `httpBackend` (today's `fetch`) or `local` (data access over the seed JSON and
   `localStorage`). Pages and generated API types do not change.
2. **A hash router in preview only.** Pages serves static files and has no rewrite rule, so
   `createHashRouter` makes refresh and deep links work under any base path. Full mode keeps
   `createBrowserRouter`.
3. **A hand-written service worker.** A small file with a precache list injected after the build
   by a dependency-free Node script. It makes the preview open offline.
4. **`Domain.Wasm`.** The business rules (configuration validation, derived sizes, bill of
   materials, adders, pricing) run as the same C# `Domain` project compiled to WebAssembly and
   called through two JSON-in, JSON-out `[JSExport]` functions. A shared set of twenty
   configurations is compared between the Api, the Domain and the built preview.

## Alternatives rejected

- **Service-worker request mocking.** Intercepting `fetch` and answering from a worker would keep
  the web code untouched, but it hides the seam inside a lifecycle that is hard to test, fails on
  first load before the worker controls the page, and makes the "no network" claim harder to
  prove. A build-time seam is visible in the code and in unit tests.
- **Blazor WebAssembly for the whole UI.** It would reuse C# end to end but replace the React
  storefront the project is about, and the runtime download is paid on every page. Only the rules
  need C#.
- **A hosted Api.** It would run the real stack, but it needs an always-on host, secrets, a
  database and ongoing cost, and a public demo with write endpoints needs abuse controls. The
  preview is explicitly the no-server form.

## Consequences

- Business rules have one implementation; data access has two (Api and local backend), which is
  why the parity test exists and why the local backend does not own rules.
- The preview does not run the order chain or the LAKESIDE job-name extension; it checks PO, job
  name and notes lengths and stores the order. The labels say so.
- The WebAssembly runtime loads only when the configurator or configured pricing needs it.
- Preview builds publish `Domain.Wasm` without the `wasm-tools` workload, so the output is not
  ahead-of-time compiled or size-optimized (`docs/PLATFORM_NOTES.md`).

## Finalized in M5

Built as decided. The seam is `web/src/backend/Backend.ts` with `httpBackend.ts` and `local/`,
chosen by `VITE_BACKEND` (`web/src/backend/index.ts`); the hash router and the registration of the
service worker are preview-only; `web/scripts/write-sw.mjs` injects the precache list into
`web/public/sw.js` after the build; `src/Domain.Wasm` publishes `Domain` without the `wasm-tools`
workload (`scripts/publish-wasm.sh`, `scripts/build-preview.sh`). The footer shows
`Build <commit> · <date>` (`web/src/app/buildInfo.ts`, set from `VITE_COMMIT` and
`VITE_BUILD_DATE`), and `.github/workflows/pages.yml` builds and deploys the preview to GitHub
Pages on pushes to `main` that touch what it reads. M3 added two more Wasm exports,
`ParseInterchange` and `BuildAcknowledgments` (`src/Domain.Wasm/PreviewExports.cs`), so the EDI
playground runs the same parser in the browser; the twenty-configuration parity test stands.
Screen classes per mode live in `web/src/app/screens.ts`: the catalog, product page,
configurator, EDI playground and What is real are Real in preview; every other screen is
Simulated and labelled. The preview has no agent lane. Contract details: `docs/PREVIEW_MODE.md`.
