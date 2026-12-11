# Northwoods Demo Supply web app

React, TypeScript (strict) and Vite front end for the Dealer Quote-to-Order POC. Northwoods Demo
Supply is a fictional company and all data is synthetic.

Milestone 0 contents: the layout with the persistent demo badge, a home page that shows the Api
health and demo settings, and a "Sign in as…" picker that talks to the storefront Api.

## Commands

```
npm run dev          Vite dev server on 5173; proxies /api and /health to VITE_API_PROXY_TARGET
                     (default http://localhost:5080)
npm run build        type-check and build to dist/
npm run lint         ESLint, zero warnings allowed
npm run format:check Prettier check
npm run typecheck    tsc over app, test and config code
npm test             Vitest with jsdom and Testing Library
npm run generate:api regenerate src/api/schema.d.ts from ../contracts/storefront.openapi.yaml
```

## Conventions

Every page module in `src/pages/` is named `*Page.tsx` and exports `demoClass`
(`real`, `simulated` or `concept`). The router passes it through the route handle and the layout
shows a "Simulated" badge or a "Concept: not implemented" ribbon accordingly.

`package.json` overrides the TypeScript peer range of `openapi-typescript` (it declares 5.x) so the
template's TypeScript 6 installs cleanly.
