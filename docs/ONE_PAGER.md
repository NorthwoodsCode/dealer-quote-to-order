# Dealer Quote-to-Order POC: one page

**Demo: fictional company and data.** Northwoods Demo Supply is an invented building-materials
dealer. Every customer, product, price and document is synthetic.

One slice of a B2B dealer platform, **configure → price → cart → order → ERP**, plus an EDI lane
and an AI-agent lane that feed the same order pipeline. .NET 10 and React. Three services start
with one command and run offline on one laptop; the browser-only preview runs on a phone.

<table>
  <tr>
    <th align="left">Preview (browser only, nothing to install)</th>
    <th align="left">Repository (code, tests, docs)</th>
  </tr>
  <tr>
    <td><img src="preview-qr.svg" width="170" alt="QR code to the published preview"></td>
    <td><img src="repo-qr.svg" width="170" alt="QR code to the GitHub repository"></td>
  </tr>
  <tr>
    <td><code>northwoodscode.github.io/dealer-quote-to-order/</code></td>
    <td><code>github.com/NorthwoodsCode/dealer-quote-to-order</code></td>
  </tr>
</table>

## What it proves

| Duty | Evidence in the repository |
|---|---|
| E-commerce development (C#/.NET, TypeScript, React) | Storefront, Api, one order handler chain for every order source |
| ERP integrations | ERP adapter with time budgets, retry, circuit breaker, price cache, transactional outbox, resumable dispatch (ADR-0007) |
| CPQ accuracy | Configurator rules engine with explanations, price breakdown, rule tests |
| EDI onboarding | X12 850/997/855/856/810 library, partner profiles, certification fixtures, price-variance guard |
| Customer-facing AI | Seven guarded MCP and WebMCP tools, audit log, evals, no submit tool (ADR-0008) |
| Production support and RCA | Ops console, fault injection, outbox retry, `docs/RCA-001-duplicate-order-on-retry.md` |
| Quality and security | Test suites at every layer, CI, threat model, secret scanning, dependency audit |
| Documentation | ADRs, runbook, a walkthrough per milestone, demo script |

## Run it

```bash
./setup.sh        # once, with network: tool restore, NuGet restore, npm ci, Playwright Chromium
./dev.sh          # MockErp (5090), Api (5080), storefront (5173); prints the admin token
./test.sh --e2e   # every suite, then the Playwright flows against the running stack
```

## What is real

Everything under `src/` and `web/` is real code. Three things are **Simulated**: the ERP
(`src/MockErp`, an unaffiliated mock of an MI-style ERP interface with chaos controls), the
trading partner (one profile and its 850 fixtures) and the model (no model runs; authored
transcripts replay under a "Replay" badge). In the preview, the catalog, the configurator and
the EDI playground are real and the sign-in, prices, orders and ops console are simulated and
labelled so. Details: `docs/DEMO_SCRIPT.md`, `docs/ARCHITECTURE.md`, the in-app "What is real" page.
