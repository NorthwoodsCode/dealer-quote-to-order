# Changelog

All notable changes to the Dealer Quote-to-Order POC. One section per milestone; the gate
checklist of each milestone is checked off here with the evidence.

## M0: Skeleton (2026-12-10, branch `m0-skeleton`)

Added

- Solution layout, build configuration, central package versions, test runner on
  Microsoft.Testing.Platform.
- Contracts v0.1.0 for the storefront Api and MockErp.
- Domain seed snapshot (three dealers, three users, three warehouses, settings) with validation.
- Api: EF Core SQLite with the initial migration, startup seed, transactional reset, demo sign-in
  with cookie sessions and the admin bearer token, anti-forgery, security headers, problem details
  with trace ids, JSON console logging.
- MockErp: landing page, health, OAuth 2.0 token endpoint (password and client-credentials grants).
- McpServer host over stdio (no tools yet).
- Web: React + TypeScript storefront shell with the demo badge, home status cards and the
  "Sign in as…" page; ESLint, Prettier, Vitest, generated API types.
- Scripts: install-free toolchain guard, `setup.sh`, `dev.sh`, `test.sh`, `demo-reset.sh`,
  `scripts/audit.sh`.
- CI workflow (dotnet, web, gitleaks, dependency audits).
- Docs: `CLAUDE.md`, `DECISIONS.md`, `KNOWN_GAPS.md`, `PLATFORM_NOTES.md`, ADR-0001, walkthrough M0.

Gate

- [x] Clean clone, after `./setup.sh` has run once: `./dev.sh` brings all three processes up in
      under 60 s. Measured 13.3 s cold (fresh `.run/`, includes a 5.5 s build) on 2026-12-10.
- [x] `./test.sh` green locally: 48 .NET tests (10 Domain, 38 Api and MockErp integration) and
      14 Vitest tests, plus ESLint, Prettier and `tsc`. The CI workflow is validated locally (YAML
      parsed, every step run by hand); it is confirmed green at the first publish.
- [x] Reset returns the database to seed in under 5 s. Measured 181 ms through `./demo-reset.sh`;
      the integration test asserts both the reported and the wall-clock duration.
