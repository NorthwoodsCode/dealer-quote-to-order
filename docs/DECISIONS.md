# Decisions

Defaults chosen where the specification is silent, each with one line of reasoning
(operating rule 9). Newest at the bottom of each section. ADRs in `docs/ADR/` hold the
decisions that deserve a page.

## Repository and process

- **Spec files live in the git-ignored `docs/private/`.** Brandon's choice on 2026-12-10; the
  README says the specification is kept outside the repository.
- **Linux only, no PowerShell twins.** Brandon dropped every `.ps1` script on 2026-12-10; the demo
  runs from one Linux laptop.
- **Install-free toolchain guard in `scripts/lib/toolchain.sh`.** The scripts load nvm when it
  exists, run `nvm use` against `.nvmrc`, prefer `~/.dotnet`, and stop with a clear message on a
  major-version mismatch. They never install anything, so a wrong machine fails fast instead of
  being silently changed.
- **`setup.sh` installs only what the checked-out tree needs.** In M0 that is tool restore, NuGet
  restore and `npm ci`; Playwright browsers and the WebAssembly workload join when M1 and M1P need
  them, so the one-time network step never pulls unused tooling.
- **Milestone branches:** `m0-skeleton`, `m1-spine`, `m1p-preview`, `m2-hardening`, `m3-edi`,
  `m4-agent`, `m5-polish`.
- **`.claude/worktrees/` is git-ignored.** The coding assistant creates throwaway worktrees there
  for isolated agents; they are never part of the repository.
- **Tier: 2 to 3 days, so the build is M0, M1 and M1P.** Brandon reported about three days before
  the interview on 2026-12-10. The cut-line rule applies: whatever is finished 48 hours before the
  interview is the demo, and the last 48 hours are rehearsal only. The demo script therefore covers
  beats 1 and 2 (configure and price, order) plus the tablet preview; beats 3 to 5 are left out, not
  faked.

## .NET build

- **`.slnx` solution file.** The XML solution format is the .NET 10 default and diffs cleanly.
- **`AnalysisLevel` latest, warnings as errors, XML docs required on every public member.** Test
  projects suppress CS1591 only, because test names are the documentation.
- **xunit.v3 on Microsoft.Testing.Platform, selected in `global.json`.** The .NET 10 SDK no longer
  runs xunit.v3 through VSTest. `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` and
  `coverlet.collector` were dropped because they are VSTest-only; a coverage package for the new
  runner needs Brandon's approval (see the M0 gate summary).
- **EF Core migrations are generated code.** `src/Api/Data/Migrations/.editorconfig` marks them
  `generated_code = true` so style rules do not fail the build on files nobody hand-edits.
- **`Edi` and `Edi.Tests` projects are created in M3**, not as empty placeholders in M0.
- **`McpServer` registers no tools until M4.** It hosts the stdio transport so the solution layout
  is complete; the tool layer it exposes does not exist yet.
- **Protocol identifiers appear in code.** Program, transaction and field names the ERP mock must
  speak are protocol, not branding; vendor names stay in docs with the "modeled on; not affiliated"
  phrasing.

## Api

- **Minimal APIs, not controllers.** ADR-0001.
- **EF entities are separate from Domain records.** Domain records are immutable positional
  records; the entities in `src/Api/Data/Entities` are the persistence shape, and the seeder maps
  one to the other.
- **`DATABASE_PATH` names the SQLite file.** `dev.sh` points it at `.run/northwoods.db`; unset,
  the Api writes `northwoods.db` into its content root. Tests use a temp file per fixture.
- **Startup migrates, then seeds only when the database is empty.** Reset is the explicit way to
  return to seed, so a restart never discards demo state by surprise.
- **Reset wipes and reseeds in one transaction and reports row counts.** Measured at 181 ms;
  the gate allows 5 s.
- **Sessions are in memory, last twelve hours and survive a reset.** Sessions are not seed data,
  and signing the ops user out while they click Reset would be hostile. They do not survive a
  restart, which is fine for a demo.
- **Anti-forgery is a double-submit cookie, no token route.** Every response issues a readable
  `XSRF-TOKEN` cookie when the request had none; state-changing `/api` calls must echo it in
  `X-XSRF-TOKEN` or get 400. Requests carrying an `Authorization` header skip the check and never
  fall back to the cookie, because browsers cannot attach that header cross-site without a
  preflight.
- **One authentication scheme covers the bearer token and the cookie.** The admin bearer token
  acts as the seeded ops user; dealer-scoped tokens, HMAC-derived from the admin token, arrive
  with the MCP server in M4.
- **`GET /api/v1/sessions/options` was added for the picker.** The specification lists the
  sign-in routes but not where the picker gets its entries.
- **`GET /api/v1/sessions/current` answers 401 when signed out**, matching "401 when
  unauthenticated"; the web app maps that to a null session.
- **Problem details carry the W3C trace id.** `traceId` is the 32-hex trace id of the request's
  `Activity`, which follows an incoming `traceparent`, so the ops log and the UI correlate.
- **JSON console logs plus a plain-text startup banner.** Logs are JSON for the integration log
  story; the admin token and database path are printed as plain lines so `dev.sh` and a human can
  read them.
- **Same-origin through the Vite proxy, no CORS.** The dev server proxies `/api` and `/health` to
  the Api, so cookies are first-party and no CORS policy is needed.
- **Unpriced line while the ERP is down keeps the specification's 503.** Brandon on 2026-12-10:
  this is a demo-only POC, no special handling for an ERP outage beyond what the spec states.

## MockErp

- **Credentials come from the environment or are generated and printed.** `dev.sh` writes them to
  the git-ignored `.run/secrets.env` (mode 600) and passes them to both services, so nothing
  secret is ever committed and a manual `dotnet run` still works.
- **Wrong user password is `invalid_grant` with 400; wrong client secret is `invalid_client`
  with 401.** RFC 6749 §5.2 distinguishes the two, and the contract was written to match.

## Web

- **Browser router in full mode.** The Vite dev server has SPA fallback. The GitHub Pages preview
  (M1P) decides its own router and service worker.
- **Demo-class convention.** Every `src/pages/*Page.tsx` exports `demoClass` (`real`,
  `simulated`, `concept`); the router passes it through the route handle and the layout renders the
  "Simulated" badge or the "Concept: not implemented" ribbon. `scripts/audit.sh` check 6 enforces
  the export and the label strings, which is how "every simulated or concept screen carries its
  label" becomes mechanical.
- **TypeScript 6 with a peer override for `openapi-typescript`.** The Vite template ships
  TypeScript 6; `openapi-typescript` 7.13 still declares a 5.x peer. `package.json` overrides the
  peer to the installed TypeScript instead of downgrading or using `--legacy-peer-deps`. Drop the
  override when the generator supports TypeScript 6.
- **Generated API types are committed and checked in CI.** `npm run generate:api` followed by
  `git diff --exit-code` keeps `src/api/schema.d.ts` in step with the contract.

## Scripts and audit

- **`dev.sh` builds once, then runs both services with `--no-build`.** A cold start measured at
  13.3 s on the development laptop; the gate allows 60 s.
- **Banned-terms check fails closed.** A missing or empty `docs/private/banned-terms.txt` fails the
  audit with a message to Brandon; `BANNED_TERMS_FILE` overrides the path. An audit that passes
  with no terms would be meaningless.
- **Work-marker check excludes `docs/KNOWN_GAPS.md` and `CLAUDE.md`.** CLAUDE.md quotes the words
  it bans; the audit script itself builds the pattern from fragments so it never matches itself.
- **Working-tree secret scan allowlists `.run/` and `.claude/worktrees/`.** Both are git-ignored;
  the first holds the generated demo credentials on purpose. The history scan has no allowlist.
- **`demo-reset.sh` distinguishes unreachable, rejected token and other failures by HTTP status.**

## Decided at kickoff for later milestones

Recorded from the kickoff review on 2026-12-10 so they are not re-decided; each gets its full
entry when its milestone starts.

- Seed JSON in `src/Domain/Seed` is the single source of demo data for the Api and the preview.
- `Domain.Wasm` stays outside the default solution build until M1P.
- Preview mode (M1P): hand-written service worker, hash router, footer commit hash written by a
  manual workflow dispatch, Lighthouse run by hand, twenty shared test configurations compared
  between preview and Api.
- Order dispatch (M1 onward): `Idempotency-Key` required from M1, status enum
  `Queued`, `Submitted`, `Shipped`, `Invoiced`, `DeadLettered`, staged dispatcher rule, per-line
  point-of-no-return recording with a `ConfirmSent` step, one-shot `timeoutAfterCommit` chaos,
  lost-`AddBatchHead` recovery through `MockLstBatchHeadByRef`, retry allow-list keyed by
  transaction name.
- MockErp (M2): `_orders` returns batch heads and confirmed orders separately.
- Handler chain (M1): transient handlers, a fresh chain per call.
- Short tiers get an "M5-lite" polish pass instead of the full M5.
