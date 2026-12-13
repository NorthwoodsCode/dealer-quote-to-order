# CLAUDE.md

Dealer Quote-to-Order POC: a spec-first .NET 10 + React proof of concept of one
slice of a B2B building-materials dealer platform (configure → price → cart →
order → ERP) plus an EDI lane and an AI-agent lane that share one order
pipeline. It runs offline on one laptop. Brand: **Northwoods Demo Supply**.

The build specification belongs to Brandon Clark and is not committed; it lives
in the git-ignored `docs/private/` folder. This file distills the rules that
apply to every change. When this file and the specification disagree, the
specification wins and this file gets fixed.

## Process rules

1. One milestone at a time, one branch per milestone (`m0-skeleton`,
   `m1-spine`, `m1p-preview`, `m2-hardening`, `m3-edi`, `m4-agent`,
   `m5-polish`). The gate for every milestone: all tests green,
   `docs/walkthrough/M{n}.md` written, `CHANGELOG.md` updated, committed,
   then stop and summarize. Never start the next milestone unasked.
2. Spec-first for any HTTP surface: edit the OpenAPI file in `contracts/`
   first, then tests, then implementation.
3. Test-first for `src/Domain` and `src/Edi`.
4. Small Conventional Commits (`feat`, `fix`, `test`, `build`, `ci`, `docs`,
   `chore`, `refactor`), scoped when useful (`feat(api): ...`). Commit locally
   only. Never push, create a remote, or touch repository settings unless
   Brandon's prompt says to; then show the exact command first and wait.
   AI-assisted commits end with the co-author trailer
   `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`. Brandon commits
   the hand-written items himself.
5. Ask before: adding a dependency outside the approved stack below, changing
   a contract that is already merged, skipping or deleting a test, or making
   any network call other than package restore.
6. No placeholder code and no TODO comments. Out-of-scope work goes in
   `docs/KNOWN_GAPS.md`. The only allowed stub is a hand-written zone that
   Brandon has not implemented yet: it carries a
   `// HAND-WRITTEN: Brandon Clark` header, XML docs, failing tests and
   `throw new NotImplementedException()`. Brandon waived this rule for M1's
   handler chain on 2026-12-10 and for M3's three zones on 2026-12-11
   (`docs/DECISIONS.md`); no later milestone has a hand-written zone.
7. Never work around a network, DNS, permission or sandbox failure. Report it
   and stop.
8. Where the spec is silent, choose the simplest default and record it in
   `docs/DECISIONS.md` with one line of reasoning. Draft ADRs in `docs/ADR/`
   when the decision is made.

## Data and safety rules

- All data is synthetic. No real company names, logos, product names or
  catalog data anywhere: code, UI, docs, commits, fixtures. The colour
  palette is the one exception, since 2026-12-13: its tokens are modeled on
  the public brand colours of a real company that is not named anywhere in
  the repository (`docs/DECISIONS.md`, "Palette").
- Show the persistent header badge `Demo: fictional company and data`.
- Never call, scrape or copy from any real company's site or system. The one
  exception was a single browser visit to that company's public home page on
  2026-12-13 to read its colours; nothing else was taken.
- Vendor names appear only in docs, phrased "modeled on public documentation
  of X; not affiliated with X". Protocol identifiers the ERP mock must speak
  (program, transaction and field names, route paths) are allowed in code.
  The MockErp landing page says "unaffiliated mock of an MI-style ERP
  interface" and names no vendor.
- No secrets in the repo. `.env.example` only. `dev.sh` generates the demo
  credentials at startup into the git-ignored `.run/secrets.env` and prints
  the admin token to the console.
- `docs/private/` is git-ignored. Nothing committed quotes its contents.
- Every screen and README section is **Real**, **Simulated** (badge
  "Simulated") or **Concept** (ribbon "Concept: not implemented"). Nothing
  simulated or concept is described as working.

## Quality bar

- Warnings are errors. Nullable on. Every public type and member has XML docs.
  No dead code, no commented-out code, one responsibility per class.
- `Domain` and `Edi` at or above 85 percent line coverage. Every Api route has
  an integration test.
- Parameterized SQL only, input validation on every endpoint and tool,
  anti-forgery on state-changing browser calls, security headers, dependency
  audit in CI.
- Errors are `application/problem+json` with a `traceId`.

## Layout

```
contracts/          storefront.openapi.yaml, mockerp.openapi.yaml (source of truth)
src/Domain/         seed snapshot, catalog, pricing, configurator rules, cart, order, handler chain
src/Edi/            X12 tokenizer, envelope, 850 reader, 997/855/856/810 writers, SSCC-18 (M3)
src/Domain.Wasm/    browser WebAssembly build for preview mode (M1P)
src/Api/            HTTP API, EF Core + SQLite, outbox dispatcher, EDI processor, tool layer, ops endpoints
src/MockErp/        ERP mock: OAuth2 token endpoint, MI-style execute endpoint, chaos controls
src/McpServer/      MCP server over stdio exposing the tool layer (M4)
web/                React + TypeScript + Vite storefront and ops console
tests/              Domain.Tests, Edi.Tests, Api.IntegrationTests, e2e (Playwright)
scripts/            audit.sh and shared shell helpers (scripts/lib/toolchain.sh)
docs/               ARCHITECTURE, ADR/, DECISIONS, KNOWN_GAPS, PLATFORM_NOTES, walkthrough/, private/ (ignored)
```

Ports: web 5173, Api 5080, MockErp 5090.

## Approved stack

.NET 10 (`global.json` pins 10.0.100, `rollForward: latestFeature`), C#
latest, ASP.NET Core minimal APIs, EF Core + SQLite,
`Microsoft.Extensions.Http.Resilience`, `ILogger` JSON console, xunit.v3 on
Microsoft.Testing.Platform, Shouldly, `Microsoft.AspNetCore.Mvc.Testing`,
`ModelContextProtocol`. Web: React, TypeScript strict, Vite, Redux Toolkit +
RTK Query, React Router, CSS modules, ESLint, Prettier, Vitest, Testing
Library, jsdom, Playwright, `openapi-typescript`. Node 24 (`.nvmrc`). CI:
GitHub Actions with build, test, lint, gitleaks, dependency audit and the
Pages deploy. Package versions are central: `Directory.Packages.props` for
NuGet, `web/package.json` for npm. Lock files are committed and restored in
locked mode.

## Commands

```
./setup.sh                  one-time network step: tool restore, NuGet restore, npm ci
./dev.sh                    start MockErp (5090), Api (5080) and web (5173); prints the admin token
./test.sh                   run every test suite and linter
./test.sh --e2e             also run the Playwright suite in tests/e2e (E2E_BROWSER_CHANNEL=chrome for the installed Chrome)
./demo-reset.sh             POST /api/v1/ops/reset with the admin token
./agent-replay.sh [task]    replay a recorded agent task against the running Api (reset first)
dotnet run --project src/Api -- evals replay [task]   the agent eval tasks against a temp database and the running ERP mock
scripts/audit.sh            pre-push audit: tests, clean tree, gitleaks, banned terms, TODOs, labels
dotnet build DealerQuoteToOrder.slnx
dotnet test DealerQuoteToOrder.slnx
dotnet ef migrations add <Name> --project src/Api --startup-project src/Api -o Data/Migrations
npm --prefix web run dev | lint | typecheck | test | build | generate:api
scripts/build-preview.sh    publish Domain.Wasm and build the browser-only preview into web/dist
./test.sh --e2e-preview     typecheck and run the Playwright preview suite against web/dist (build first)
npm --prefix tests/e2e run screenshots   re-capture docs/screenshots against the running stack (reset first)
npm --prefix web run build:preview | preview:serve
```

Toolchain: the scripts never rely on the interactive shell profile. They load
nvm when it exists, run `nvm use` against `.nvmrc`, put `~/.dotnet` on `PATH`
when present, and exit with a clear message when the Node or .NET major
version does not match. They install nothing. Linux only; there are no
PowerShell twins.
