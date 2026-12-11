# Dealer Quote-to-Order POC

> **Demo: fictional company and data.** Northwoods Demo Supply is an invented building-materials dealer platform. Every customer, product, price and document in this repository is synthetic.

A small, runnable proof of concept of one slice of a B2B building-materials dealer platform: **configure → quote → order → ERP**, plus an EDI lane and an AI-agent lane that share the same order pipeline. Runs offline on one laptop with one command.

Status: Milestones 0, 1, 1P and 2 complete; the browser-only preview is published at https://northwoodscode.github.io/dealer-quote-to-order/ (everything it does is Simulated and stays in the browser). Three services start with one command; the storefront signs in, searches the catalog, configures an entry door, prices it, keeps a cart and places an order. The Api queues the order and a background dispatcher delivers it to the ERP mock in recorded steps, so a retry after a lost response never creates a second ERP order; every ERP read has a time budget, a circuit breaker and a short cache whose fallback is labelled on the page; the ops console at `/ops` shows the integration log by trace id, the outbox with retry, the ERP's orders and the chaos controls that inject latency, errors, an outage or a lost Confirm into the mock. The architecture diagram and the remaining rows of the table below land with the milestones that build them.

## Quick start (Linux)

Prerequisites, installed by you, never by the scripts: .NET 10 SDK (Microsoft build, `~/.dotnet`), Node 24 (via nvm, pinned in `.nvmrc`), `gitleaks` for the pre-push audit.

```bash
./setup.sh        # once, with network: tool restore, NuGet restore, npm ci, Playwright Chromium
./dev.sh          # starts MockErp (5090), Api (5080) and the storefront (5173); prints the admin token
./test.sh         # every test suite and linter
./test.sh --e2e   # the same, plus the Playwright suite in tests/e2e (starts the stack through dev.sh)
./demo-reset.sh   # returns the demo data to its seed
npm --prefix tests/e2e test   # Playwright only; E2E_BROWSER_CHANNEL=chrome uses the installed Chrome
scripts/build-preview.sh          # publish Domain.Wasm and build the browser-only preview into web/dist
npm --prefix web run preview:serve # serve the preview at http://localhost:4173/dealer-quote-to-order/
./test.sh --e2e-preview           # the Playwright preview suite against web/dist (build first)
scripts/audit.sh  # pre-push audit: tests, clean tree, secret scan, banned terms, work markers, labels
```

The scripts check the .NET and Node major versions against `global.json` and `.nvmrc` and stop with a clear message when they differ. Demo credentials are generated into the git-ignored `.run/secrets.env` on the first `./dev.sh`.

Milestone walkthroughs live in [docs/walkthrough/](docs/walkthrough/); decisions in [docs/DECISIONS.md](docs/DECISIONS.md); what is deliberately not built yet in [docs/KNOWN_GAPS.md](docs/KNOWN_GAPS.md).

## Preview mode

Preview mode is the storefront built to run entirely in the browser, for a phone or tablet with
nothing to install. It uses the same configurator and pricing rules as the full version (the C#
`Domain` project compiled to WebAssembly), keeps the cart and orders in the browser's local
storage, opens offline after one visit (the pages that need the rules work offline once the
runtime has been fetched once), and shows a banner on every page saying what is simulated or
absent. It does not run the ERP, the order queue, the order handler chain or the agent tools.

Build and serve it locally (needs the .NET SDK and Node, see Quick start):

```bash
scripts/build-preview.sh
npm --prefix web run preview:serve   # http://localhost:4173/dealer-quote-to-order/
```

The published preview is at <https://northwoodscode.github.io/dealer-quote-to-order/> (GitHub Pages, deployed
from `main` by `.github/workflows/pages.yml`; `docs/preview-qr.svg` encodes the same URL for a
phone). The full version is the three-service stack started by `./dev.sh`. In preview, the sign-in picker, the prices and availability, and
order submission (numbers `P-000001` and up) are **Simulated** and labelled so; the ops console
needs the full version and says so; the screens that only describe the full system are listed on
the in-app "What is real" page.

## Real, simulated, concept

| Class | Meaning | In this repo |
|---|---|---|
| Real | Code in this repository does the work | Seed model and validation, demo sign-in with cookie sessions and anti-forgery, transactional reset, problem details with trace ids, the storefront shell (M0); catalog, configurator rules, pricing, cart, order handler chain (M1); ERP client budgets, retry and circuit breaker, price and availability cache with labelled fallback, transactional outbox with a resumable background dispatcher, integration log keyed by the browser's trace id, ops console (M2) |
| Simulated | Stand-in for a system this project does not own | ERP (`src/MockErp`: OAuth token endpoint in M0, order interface from M1, chaos faults and batch lookup from M2), trading partner, hosted model; in preview mode also the sign-in picker, prices, availability, order submission and the ops console (a sentence saying it needs the full version) |
| Concept | Static mock-up of an idea that is not built | None yet |

## AI-assistance note

This repository was built spec-first with Claude Code from a build specification that is kept outside the repository. Hand-written parts carry a `// HAND-WRITTEN: Brandon Clark` header and are committed by the author himself; AI-assisted commits carry the tool's co-author trailer. For M1 the author waived the hand-written rule for the handler chain's two zones, recorded in `docs/DECISIONS.md`.

## License

MIT. See [LICENSE](LICENSE).
