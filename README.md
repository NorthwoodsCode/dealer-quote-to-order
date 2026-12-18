# Dealer Quote-to-Order POC

[![CI](https://github.com/NorthwoodsCode/dealer-quote-to-order/actions/workflows/ci.yml/badge.svg)](https://github.com/NorthwoodsCode/dealer-quote-to-order/actions/workflows/ci.yml)
[![Pages](https://github.com/NorthwoodsCode/dealer-quote-to-order/actions/workflows/pages.yml/badge.svg)](https://github.com/NorthwoodsCode/dealer-quote-to-order/actions/workflows/pages.yml)
[![Release](https://img.shields.io/github/v/tag/NorthwoodsCode/dealer-quote-to-order?label=release)](https://github.com/NorthwoodsCode/dealer-quote-to-order/tags)

> **Demo: fictional company and data.** Northwoods Demo Supply is an invented building-materials
> dealer platform. Every customer, product, price and document in this repository is synthetic.

**[Live preview](https://northwoodscode.github.io/dealer-quote-to-order/)** (browser-only, Simulated parts labelled) · [Guided tour](https://northwoodscode.github.io/dealer-quote-to-order/#/?tour=welcome) (eight stops, about three minutes) · [Demo script](docs/DEMO_SCRIPT.md) · [Architecture](docs/ARCHITECTURE.md) · [Quick start](#quick-start-linux) · [Real, simulated, concept](#real-simulated-concept)

[![The door configurator pricing a configured entry door, with the rules engine's price breakdown](docs/screenshots/configurator.png)](https://northwoodscode.github.io/dealer-quote-to-order/)

## Sixty-second overview

A runnable proof of concept of one slice of a B2B building-materials dealer platform:
**configure → price → cart → order → ERP**, plus an EDI lane and an AI-agent lane that feed the same
order pipeline. .NET 10 minimal APIs, EF Core on SQLite, React with TypeScript; three services start
with one command and run offline on one laptop. A buyer signs in, configures an entry door against a
rules engine that explains every violation, sees a priced breakdown, and places an order. The Api
queues the order in a transactional outbox and a background dispatcher delivers it to an ERP mock in
recorded, resumable steps, so a lost response never creates a second ERP order. Every ERP read has a
time budget, a circuit breaker and a short cache whose fallback is labelled on the page. A trading
partner's X12 850 dropped in an inbox folder becomes an order through the same chain and is answered
with a 997 and an 855, then an 856 and an 810 when the ERP ships and invoices. A language-model agent
gets seven guarded tools over MCP and WebMCP, scoped to one dealer, capped, audited and switchable
off, and can never submit: a person reviews the agent-prepared cart. An ops console shows the
integration log by trace id, the outbox, the EDI documents, the agent audit log, the chaos controls
that break the ERP on purpose, and a one-click reset. A browser-only preview of the storefront runs
the same C# rules as WebAssembly on a phone, with everything it cannot do labelled **Simulated**,
and a guided tour of eight stops that points while you click.

Status: every milestone (0, 1, 1P, 2, 3, 4 and 5) is complete and the gate commit is tagged
`v1.0-demo`. The preview is published at
<https://northwoodscode.github.io/dealer-quote-to-order/>. Start with
[docs/DEMO_SCRIPT.md](docs/DEMO_SCRIPT.md) for the three-minute and eight-minute tours,
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the design, and
[docs/walkthrough/](docs/walkthrough/) for one walkthrough per milestone with its gate evidence.

## Architecture

```mermaid
flowchart LR
  subgraph Browser
    SF[Storefront and ops console<br/>React, RTK Query]
    WM[WebMCP tools<br/>registered by the page]
  end
  subgraph Api["Api (.NET 10, SQLite)"]
    HC[Handler chain<br/>validate, price, entitle, persist]
    PR[Pricing<br/>cache, budgets, breaker]
    OB[Outbox dispatcher<br/>resumable steps]
    EP[EDI processor<br/>inbox watcher, X12 writers]
    AG[Agent tool layer<br/>scope, caps, audit, kill switch]
    OPS[Ops endpoints<br/>log, chaos, reset]
  end
  ERP[MockErp<br/>OAuth2, MI-style execute, chaos]
  FS[(EDI inbox and outbox<br/>per partner)]
  MCP[McpServer over stdio] --> AG
  CLIENT[External MCP client] --> MCP
  SF --> HC
  SF --> OPS
  WM --> AG
  HC --> OB
  HC --> PR
  PR --> ERP
  OB --> ERP
  ERP -- ship and invoice events --> EP
  FS --> EP
  EP --> HC
  EP --> FS
  AG --> HC
```

Preview mode has no Api: the storefront runs the `Domain` project as WebAssembly with a local
backend in the browser and a hand-written service worker ([docs/PREVIEW_MODE.md](docs/PREVIEW_MODE.md)).

## Stack

Versions are pinned in `global.json`, `.nvmrc`, `Directory.Packages.props` and the two
`package.json` files; the lock files are committed and restored in locked mode.

| Layer | Technology | Where |
|---|---|---|
| Services | .NET 10, ASP.NET Core minimal APIs, EF Core 10 on SQLite with migrations, `Microsoft.Extensions.Http.Resilience` (Polly time budgets, retry, circuit breaker), structured `ILogger` JSON console with trace ids, `application/problem+json` errors | `src/Api`, `src/MockErp` |
| Domain and EDI | C# class libraries with no package references: seed snapshot, catalog, pricing, configurator rules, cart, order, handler chain; X12 tokenizer, envelopes, 850 reader, 997/855/856/810 writers, SSCC-18 | `src/Domain`, `src/Edi` |
| Agent lane | `ModelContextProtocol` server over stdio, WebMCP tool registration in the browser, recorded-transcript replay runner and eval command | `src/McpServer`, `src/Api/Agent`, `evals/` |
| Preview mode | The `Domain` project compiled to WebAssembly (`Microsoft.NET.Sdk.WebAssembly`), a local backend in the browser and a hand-written service worker; deployed to GitHub Pages | `src/Domain.Wasm`, `web/src/backend` |
| Web | React 19, TypeScript (strict), Vite 8, Redux Toolkit with RTK Query, React Router 8, CSS modules, types generated from the OpenAPI contract with `openapi-typescript`, ESLint and Prettier | `web/` |
| Contracts | OpenAPI 3 as the source of truth for every HTTP surface, edited before tests and code | `contracts/storefront.openapi.yaml`, `contracts/mockerp.openapi.yaml` |
| Tests | xunit.v3 on Microsoft.Testing.Platform with Shouldly and in-process hosts (`Microsoft.AspNetCore.Mvc.Testing`); Vitest with Testing Library and jsdom; Playwright against the installed Chrome (`E2E_BROWSER_CHANNEL=chrome`) in full mode, preview mode and against the live preview | `tests/Domain.Tests`, `tests/Edi.Tests`, `tests/Api.IntegrationTests`, `tests/e2e` |
| Tooling and CI | Linux shell scripts only (`setup.sh`, `dev.sh`, `test.sh`, `demo-reset.sh`, `agent-replay.sh`, `scripts/`), Node 24, GitHub Actions with build, test, lint, gitleaks secret scan, dependency audit and the Pages deploy; `scripts/audit.sh` is the pre-push gate | `.github/workflows/`, `scripts/` |

The suites hold 1034 .NET tests, 328 Vitest tests, 67 full-mode and 47 preview-mode Playwright
tests (the `v1.0-demo` tag held 995, 196, 41 and 22); `Domain` and `Edi` are test-first and the
Api has an integration test per route.
Warnings are errors, nullable is on and every public type carries XML docs. Ports: web 5173, Api
5080, MockErp 5090.

## What it proves

| Duty | Evidence |
|---|---|
| E-commerce development (C#/.NET, TypeScript, React) | `web/` storefront and ops console (inline checkout validation, stale-price repricing, catalog states, a trace id on every error), `src/Api` minimal APIs, one handler chain for every order source (`src/Domain/Handlers`, ADR-0003) |
| ERP integrations | `src/Api/Erp` client with time budgets, retry and circuit breaker, `src/Api/Pricing` cache with labelled fallback, transactional outbox and resumable dispatcher (`src/Api/Outbox`, ADR-0002, ADR-0007) |
| CPQ accuracy | Configurator rules with explanations, a price breakdown and a "Fix" per violation (`src/Domain/Configurator`, `docs/CONFIGURATOR_RULES.md`), a door drawn from the selections that swings open and an exploded bill of materials (`web/src/components/doorModel.ts`), a need-by date checked against the lead time on the configurator and the cart (`web/src/components/NeedBy.tsx`, Simulated: calendar days), rule tests in `tests/Domain.Tests` |
| EDI onboarding | X12 library (`src/Edi`: 850 reader, 997/855/856/810 writers, SSCC-18), partner profiles (`edi/partners`), certification fixtures and `edi certify`, price-variance guard (ADR-0006), the acknowledged price against the invoiced one per PO line (`src/Edi/Reconciliation`), a per-partner choice of which price the 855 names inside the tolerance (ADR-0009) |
| Customer-facing AI | Seven guarded MCP and WebMCP tools, audit log, ten eval tasks, no submit tool (`src/Api/Agent`, `src/McpServer`, `docs/AGENT_SAFETY.md`, ADR-0008) |
| Production support and RCA | Ops console (`/ops`) with overview tiles, chaos presets and a chaos banner, the order timeline stepper, fault injection in the ERP mock, outbox retry, `docs/RCA-001-duplicate-order-on-retry.md`, `docs/RUNBOOK.md` |
| Quality and security | Tests at every layer, CI with build, lint, tests, secret scan and dependency audit, `docs/SECURITY.md`, `scripts/audit.sh` |
| Documentation | `docs/ADR/`, `docs/RUNBOOK.md`, `docs/walkthrough/`, `docs/DEMO_SCRIPT.md`, `docs/AZURE_MAPPING.md`, `docs/PLATFORM_NOTES.md` |

## Quick start (Linux)

Prerequisites, installed by you, never by the scripts: .NET 10 SDK (Microsoft build, `~/.dotnet`),
Node 24 (via nvm, pinned in `.nvmrc`), `gitleaks` for the pre-push audit.

```bash
./setup.sh        # once, with network: tool restore, NuGet restore, npm ci, Playwright Chromium
./dev.sh          # starts MockErp (5090), Api (5080) and the storefront (5173); prints the admin token
./test.sh         # every test suite and linter
./test.sh --e2e   # the same, plus the Playwright suite in tests/e2e (starts the stack through dev.sh)
./demo-reset.sh   # returns the demo data to its seed
./agent-replay.sh [task]   # replays a recorded agent task against the running Api (reset first)
dotnet run --project src/Api -- evals replay   # the ten agent eval tasks against a temp database and the running ERP mock
dotnet run --project src/Api -- edi certify BIGBOX   # the EDI certification scenarios against the running stack
npm --prefix tests/e2e test   # Playwright only; E2E_BROWSER_CHANNEL=chrome uses the installed Chrome
npm --prefix tests/e2e run screenshots   # re-captures docs/screenshots against the running stack
scripts/build-preview.sh          # publish Domain.Wasm and build the browser-only preview into web/dist
npm --prefix web run preview:serve # serve the preview at http://localhost:4173/dealer-quote-to-order/
./test.sh --e2e-preview           # the Playwright preview suite against web/dist (build first)
scripts/audit.sh  # pre-push audit: tests, clean tree, secret scan, banned terms, work markers, labels
```

The scripts check the .NET and Node major versions against `global.json` and `.nvmrc` and stop with
a clear message when they differ. Demo credentials are generated into the git-ignored
`.run/secrets.env` on the first `./dev.sh`. Sign in as `Hometown Buyer`, `Lakeside Buyer` or
`Northwoods Ops` from the sign-in page; there are no passwords in the demo.

The storefront and the ops console have a dark theme. They follow the operating system's colour
scheme until the sun/moon switch in the header is first used; each click then pins dark or light,
and the choice is kept in the browser (`localStorage` key `northwoods-theme`). The browser-only
preview has the same switch.

## Screenshots

Captured by `npm --prefix tests/e2e run screenshots` against the running stack after a reset.

| | |
|---|---|
| ![Configurator with the price breakdown](docs/screenshots/configurator.png) Configurator with rules and the price breakdown | ![Order timeline](docs/screenshots/order-timeline.png) Order page with the ERP order number and timeline |
| ![Ops console](docs/screenshots/ops-console.png) Ops console: integration log, outbox, chaos controls | ![EDI document](docs/screenshots/edi-document.png) An inbound 850 with its price variances |
| ![Agent-prepared cart](docs/screenshots/agent-prepared-cart.png) Agent-prepared cart under review | ![Agent audit log](docs/screenshots/agent-audit-log.png) The agent audit log after a replay |
| ![Configurator in the dark theme](docs/screenshots/configurator-dark.png) The configurator in the dark theme (the other pictures are light) | |

## Real, simulated, concept

| Class | Meaning | In this repository |
|---|---|---|
| Real | Code in this repository does the work | Everything except the stand-ins and the concept below: the storefront and ops console, the Api with its handler chain, pricing cache, outbox dispatcher, EDI processor, agent tool layer and ops endpoints, the X12 library, the configurator rules, the MCP server, the replay runner, the eval and certify commands, the preview build |
| Simulated | Stand-in for a system this project does not own, badged "Simulated" where it appears | The ERP (`src/MockErp`, an unaffiliated mock of an MI-style ERP interface with chaos controls), the trading partner (the `BIGBOX` profile and its 850 fixtures), the model (none runs in the demo; authored transcripts replay under the "Replay" badge; a live model needs an external MCP client with a dealer token); in preview mode also the sign-in picker, prices, availability, order submission, the orders and the ops console |
| Concept | Described but not built, ribboned "Concept: not implemented" where it appears | The agent lane inside the preview build, which has no Api, listed as Concept on the in-app "What is real" page; the **Quote outcomes** page (`/insights/quote-outcomes`, nav "Insights"), which counts what became of twelve synthetic quotes because the storefront keeps no quote ledger (`docs/DECISIONS.md`). No concept screen was added in M5 |

## Documentation

- [docs/DEMO_SCRIPT.md](docs/DEMO_SCRIPT.md): three-minute and eight-minute tracks, recovery per beat, pre-flight checklist; [docs/ONE_PAGER.md](docs/ONE_PAGER.md) is the printable page with the QR codes.
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/ADR/](docs/ADR/) (eight accepted decisions), [docs/DECISIONS.md](docs/DECISIONS.md) (every default chosen where the specification was silent).
- [docs/SECURITY.md](docs/SECURITY.md) and [docs/AGENT_SAFETY.md](docs/AGENT_SAFETY.md): threat models; [docs/RUNBOOK.md](docs/RUNBOOK.md) and [docs/RCA-001-duplicate-order-on-retry.md](docs/RCA-001-duplicate-order-on-retry.md): operations.
- [docs/AZURE_MAPPING.md](docs/AZURE_MAPPING.md): what each piece would become in Azure; [docs/PLATFORM_NOTES.md](docs/PLATFORM_NOTES.md): the public documentation each pattern is modeled on, as a study guide.
- [docs/KNOWN_GAPS.md](docs/KNOWN_GAPS.md): what is deliberately not built; [docs/PREVIEW_MODE.md](docs/PREVIEW_MODE.md): the browser-only build; [docs/walkthrough/](docs/walkthrough/): one walkthrough per milestone.

## AI-assistance note

This repository was built spec-first with Claude Code from a build specification that is kept
outside the repository. Hand-written parts carry a `// HAND-WRITTEN: Brandon Clark` header and are
committed by the author himself; AI-assisted commits carry the tool's co-author trailer. For M1
(the handler chain's two zones) and M3 (the segment reader's core loop, the SSCC-18 check digit and
the variance report query) the author waived the hand-written rule and the tool wrote the bodies
against the committed tests, recorded in `docs/DECISIONS.md`.

## More from the same author

- [quadflow](https://github.com/NorthwoodsCode/quadflow): a four-role orchestrator for Claude Code with a recorded live run.
- [fundamentals](https://github.com/NorthwoodsCode/fundamentals): a teaching reference of software concepts, including the four-agent coding workflow.
- [ai-cyber-defense-accelerator](https://github.com/NorthwoodsCode/ai-cyber-defense-accelerator): a spec-first React and TypeScript demo on GitHub Pages.
- [Resume site](https://northwoodscode.github.io/resume/): the evidence behind the projects.

## License

MIT. See [LICENSE](LICENSE).

## Public site analytics

The GitHub Pages site uses [Umami Cloud](https://umami.is/) for aggregate traffic. The shared portfolio dashboard groups this project under `quote-to-order`. On the live site, each eligible page load sends a pageview and a successful simulated order sends `preview-order-submitted`. The reports include browser, device and approximate location. No analytics cookies, replay, form data, query strings, URL fragments, or user identifiers supplied by the app. The browser sends normal connection metadata to Umami. The application does not require analytics to start or work.

Local builds, automated browsers, offline sessions and browsers signaling Global Privacy Control or Do Not Track are excluded. To opt out on this browser across the portfolio, set `localStorage.setItem('umami.disabled', '1')` on the Pages origin and reload. Remove that key to opt back in.

The locally served [Umami tracker](https://cloud.umami.is/script.js) is an unmodified MIT-licensed copy in `web/public/umami/script.js` (SHA-256 `417a0b92f86899cb94acadcfabc431f1dbff2cb8d2b131f029580e3fd26713dd`). Review changes and rerun privacy checks before replacing it. Clear the public website ID in `web/public/analytics.js` and redeploy to stop collection.
