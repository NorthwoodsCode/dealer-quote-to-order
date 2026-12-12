# Dealer Quote-to-Order POC

> **Demo: fictional company and data.** Northwoods Demo Supply is an invented building-materials dealer platform. Every customer, product, price and document in this repository is synthetic.

A small, runnable proof of concept of one slice of a B2B building-materials dealer platform: **configure → quote → order → ERP**, plus an EDI lane and an AI-agent lane that share the same order pipeline. Runs offline on one laptop with one command.

Status: Milestones 0, 1, 1P, 2, 3 and 4 complete (`docs/walkthrough/`); the browser-only preview is published at https://northwoodscode.github.io/dealer-quote-to-order/ (everything it does is Simulated and stays in the browser). Three services start with one command; the storefront signs in, searches the catalog, configures an entry door, prices it, keeps a cart and places an order. The Api queues the order and a background dispatcher delivers it to the ERP mock in recorded steps, so a retry after a lost response never creates a second ERP order; every ERP read has a time budget, a circuit breaker and a short cache whose fallback is labelled on the page; the ops console at `/ops` shows the integration log by trace id, the outbox with retry, the ERP's orders and the chaos controls that inject latency, errors, an outage or a lost Confirm into the mock. The EDI lane reads a trading partner's X12 850 from a watched inbox folder, answers with a 997 and an 855, places the order through the same chain, and writes an 856 with SSCC-18 labels and an 810 when the ERP mock ships and invoices; the ops console lists every EDI document raw and parsed next to a price-variance report, and an EDI playground runs the same parser in both run modes. The agent lane gives a language-model agent seven tools over MCP and WebMCP (read the catalog, prices, stock, the cart and the orders; change the cart's lines; never submit), scoped to one dealer, capped, switchable off from the ops console and written to an audit log; a person submits the agent-prepared cart, and ten authored transcripts replay the story offline under a "Replay" badge. The architecture diagram and the remaining rows of the table below land with the milestones that build them.

## Quick start (Linux)

Prerequisites, installed by you, never by the scripts: .NET 10 SDK (Microsoft build, `~/.dotnet`), Node 24 (via nvm, pinned in `.nvmrc`), `gitleaks` for the pre-push audit.

```bash
./setup.sh        # once, with network: tool restore, NuGet restore, npm ci, Playwright Chromium
./dev.sh          # starts MockErp (5090), Api (5080) and the storefront (5173); prints the admin token
./test.sh         # every test suite and linter
./test.sh --e2e   # the same, plus the Playwright suite in tests/e2e (starts the stack through dev.sh)
./demo-reset.sh   # returns the demo data to its seed
./agent-replay.sh [task]   # replays a recorded agent task against the running Api (reset first)
dotnet run --project src/Api -- evals replay   # runs the ten agent eval tasks against a temp database and the running ERP mock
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

## EDI lane

The Api watches `edi/inbox/<partner>/` (`./dev.sh` creates one inbox and one outbox per profile in
`edi/partners/`; `EDI_ROOT` moves the folder). Drop an X12 850 there, or use the drop control on the
ops console's EDI page, and within two polls the partner has a 997 and an 855 in
`edi/outbox/<partner>/`, the order has gone through the same chain as a storefront order, and the
ops console shows the document raw and parsed next to its variance rows. Shipping the ERP order
from the console posts ship and invoice events from the mock to the Api, which writes an 856 with
SSCC-18 labels and an 810. Fixtures live in `edi/fixtures/` with their expected acknowledgments, the
partner profile in `edi/partners/BIGBOX.json`, and the playground at `/edi/playground` runs the same
parser in the full version and in the preview.

```bash
dotnet run --project src/Api -- edi certify BIGBOX   # with ./dev.sh running: seven scenarios, PASS or FAIL each
```

## Agent lane

The seven agent tools live under `/api/v1/agent` and are reached three ways: `src/McpServer` is a
stdio MCP server any MCP client can run with `API_URL` and a `DEALER_TOKEN` (`./dev.sh` prints the
tokens and a ready client configuration); the storefront page registers three WebMCP tools in a
browser with the origin trial while the operator's flag and the kill switch are on; and the ops
console's Agent section replays ten authored transcripts (`evals/tasks/`) against the live data
under a "Replay" badge. There is no submit tool: an agent prepares a cart, the cart page says
"Agent-prepared cart: review before submitting.", and a person submits it, so the order says
`source: agent`. Every call is scoped to one dealer, validated, capped (quantity per line, lines per
cart, calls per minute), refused as 503 while the kill switch is off, and written to the audit log
the ops console shows. A dealer token reaches only the agent routes. No model runs in the repository
and no API key lives here; the threat model is `docs/AGENT_SAFETY.md` and the decision is ADR-0008.

```bash
./agent-replay.sh                                   # with ./dev.sh running: the reorder story, step by step
dotnet run --project src/Api -- evals replay        # ten tasks, PASS or FAIL each, exit 0, 1 or 2
API_URL=http://localhost:5080 DEALER_TOKEN=<from dev.sh> dotnet run --project src/McpServer   # the stdio server
```

## Real, simulated, concept

| Class | Meaning | In this repo |
|---|---|---|
| Real | Code in this repository does the work | Seed model and validation, demo sign-in with cookie sessions and anti-forgery, transactional reset, problem details with trace ids, the storefront shell (M0); catalog, configurator rules, pricing, cart, order handler chain (M1); ERP client budgets, retry and circuit breaker, price and availability cache with labelled fallback, transactional outbox with a resumable background dispatcher, integration log keyed by the browser's trace id, ops console (M2); X12 004010 segment reader, envelope validation, 850 reader, 997/855/856/810 writers, partner profiles with item cross-reference and unit map, price-variance guard with a per-partner policy, SSCC-18 labels, inbox watcher and outbox files, EDI documents and variance report in the ops console, EDI playground in both modes, `edi certify` command (M3; the segment reader's core loop, the check digit and the report query are hand-written zones); the agent tool layer with customer scoping, caps, rate limit, kill switch and audit log, per-dealer demo tokens, the MCP server over stdio, the WebMCP tool registration, the replay runner and the `evals replay` command (M4) |
| Simulated | Stand-in for a system this project does not own | ERP (`src/MockErp`: OAuth token endpoint in M0, order interface from M1, chaos faults and batch lookup from M2, ship and invoice events from M3), trading partner (the `BIGBOX` profile and its 850 fixtures), the model (none runs in the demo; a live model needs an external MCP client with a dealer token) and the authored replay transcripts shown under the "Replay" badge (M4); in preview mode also the sign-in picker, prices, availability, order submission and the ops console (a sentence saying it needs the full version) |
| Concept | Static mock-up of an idea that is not built | The agent lane in the preview build, which has no Api: listed as Concept on the in-app "What is real" page (M4) |

## AI-assistance note

This repository was built spec-first with Claude Code from a build specification that is kept outside the repository. Hand-written parts carry a `// HAND-WRITTEN: Brandon Clark` header and are committed by the author himself; AI-assisted commits carry the tool's co-author trailer. For M1 (the handler chain's two zones) and M3 (the segment reader's core loop, the SSCC-18 check digit and the variance report query) the author waived the hand-written rule and the tool wrote the bodies against the committed tests, recorded in `docs/DECISIONS.md`.

## License

MIT. See [LICENSE](LICENSE).
