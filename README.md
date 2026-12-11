# Dealer Quote-to-Order POC

> **Demo: fictional company and data.** Northwoods Demo Supply is an invented building-materials dealer platform. Every customer, product, price and document in this repository is synthetic.

A small, runnable proof of concept of one slice of a B2B building-materials dealer platform: **configure → quote → order → ERP**, plus an EDI lane and an AI-agent lane that share the same order pipeline. Runs offline on one laptop with one command.

Status: Milestone 0 (skeleton) complete. Three services start with one command, the storefront shell and demo sign-in work, and the Api serves health, settings, sessions and a transactional reset over a seeded SQLite database. The architecture diagram and the remaining rows of the table below land with the milestones that build them.

## Quick start (Linux)

Prerequisites, installed by you, never by the scripts: .NET 10 SDK (Microsoft build, `~/.dotnet`), Node 24 (via nvm, pinned in `.nvmrc`), `gitleaks` for the pre-push audit.

```bash
./setup.sh        # once, with network: tool restore, NuGet restore, npm ci, Playwright Chromium
./dev.sh          # starts MockErp (5090), Api (5080) and the storefront (5173); prints the admin token
./test.sh         # every test suite and linter
./test.sh --e2e   # the same, plus the Playwright suite in tests/e2e (starts the stack through dev.sh)
./demo-reset.sh   # returns the demo data to its seed
npm --prefix tests/e2e test   # Playwright only; E2E_BROWSER_CHANNEL=chrome uses the installed Chrome
scripts/audit.sh  # pre-push audit: tests, clean tree, secret scan, banned terms, work markers, labels
```

The scripts check the .NET and Node major versions against `global.json` and `.nvmrc` and stop with a clear message when they differ. Demo credentials are generated into the git-ignored `.run/secrets.env` on the first `./dev.sh`.

Milestone walkthroughs live in [docs/walkthrough/](docs/walkthrough/); decisions in [docs/DECISIONS.md](docs/DECISIONS.md); what is deliberately not built yet in [docs/KNOWN_GAPS.md](docs/KNOWN_GAPS.md).

## Real, simulated, concept

| Class | Meaning | In this repo |
|---|---|---|
| Real | Code in this repository does the work | Seed model and validation, demo sign-in with cookie sessions and anti-forgery, transactional reset, problem details with trace ids, the storefront shell (M0) |
| Simulated | Stand-in for a system this project does not own | ERP (`src/MockErp`: OAuth token endpoint in M0, order interface from M1), trading partner, hosted model |
| Concept | Static mock-up of an idea that is not built | None yet |

## AI-assistance note

This repository was built spec-first with Claude Code from a build specification that is kept outside the repository. Hand-written parts carry a `// HAND-WRITTEN: Brandon Clark` header and are committed by the author himself; AI-assisted commits carry the tool's co-author trailer. For M1 the author waived the hand-written rule for the handler chain's two zones, recorded in `docs/DECISIONS.md`.

## License

MIT. See [LICENSE](LICENSE).
