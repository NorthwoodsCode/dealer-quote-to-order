# Known gaps

Work that is out of scope for the milestones merged so far, listed here instead of as TODO
comments (operating rule 6). Each line says which milestone closes it, or that it needs a decision.

## After M1

- **The handler chain's two zones were not hand-written.** The spec reserves `HandlerBase.NextAsync`
  and `HandlerChainBuilder.Build` for Brandon; they were stubbed with failing tests at stop one, and
  on 2026-12-10 he waived the rule for M1 and had the tool write the bodies. If the hand-written
  proof matters later, rewrite the two bodies by hand; the six `HandlerChainTests` define them.
- **The browser gate proofs are narrow.** The prices-differ spec asserts only that the two
  customers' prices differ, not the amounts (those are pinned at API level for `ENTRY-DOOR-SYS`);
  the rules spec shows the two fire-rating violations in the UI, the other eight only at Domain and
  Api level; the order-flow spec submits the default door. Enough for the gate wording, thin for
  regression; widen when the configurator UI settles.
- **Order dispatch runs inline in the submit request.** The outbox row is written, then dispatched
  before the 202 is sent (the staged dispatcher rule in `docs/DECISIONS.md`). M2 moves dispatch to
  a background service with retries, dead-lettering and the chaos controls; the per-line progress
  and the `ConfirmSent` point of no return are already recorded so that move changes no handler.
- **Pricing `source` is never `cache`.** M1 answers `live` or `stale`; the short TTL cache that
  produces `cache` arrives with M2.
- **No integration log table yet.** ERP calls are logged to the JSON console only; the table the
  ops console reads lands in M2.
- **MockErp has no chaos controls and no ship events.** `/_chaos` is M2, `/_events/ship` is M3.
- **Playwright runs on the machine's Chrome unless `setup.sh` has installed the bundled
  Chromium.** The suite needs all three services; it is not part of `test.sh`'s default run.
- **A `Confirm` whose outcome is unknown stays pending.** When the ERP times out after
  `ConfirmSent` was saved, the dispatcher does not resend `Confirm`; M2 adds the
  `MockLstBatchHeadByRef` lookup that resolves it, and the same lookup covers a retried
  `AddBatchHead` that created a second batch.
- **The ERP token refresh at expiry is untested.** The mock's token lifetime is fixed at an hour;
  the 401 refresh path is tested instead.
- **Order detail queries log an EF Core split-query advisory.** Several collections load in one
  query; it is a log line, not a build warning, and `AsSplitQuery` is a one-line change if the
  order grows.
- **Code coverage is still not measured** (see "After M0").

## After M0

- **Code coverage is not measured.** `coverlet.collector` only works with VSTest and was dropped
  when the tests moved to Microsoft.Testing.Platform. The 85 percent gate for `Domain` and `Edi`
  needs a coverage package for the new runner; proposed `Microsoft.Testing.Extensions.CodeCoverage`,
  awaiting Brandon's approval.
- **Dealer-scoped bearer tokens are not issued.** Only the admin token exists. Dealer tokens
  (HMAC-derived from the admin token, one per customer) arrive with the MCP server in M4.
- **No page-level simulated or concept screens exist yet.** M1 tags ERP-sourced widgets
  "ERP: simulated"; the first whole-page "Simulated" surface (the preview backend) is M1P and the
  concept ribbons arrive with the ops console.
- **`GET /health` 503 path is untested.** It needs a database failure injected into the test host;
  M2 adds the resilience tests that make this cheap.
- **`docs/ARCHITECTURE.md`, `RUNBOOK.md`, `SECURITY.md`, `AGENT_SAFETY.md`, `AZURE_MAPPING.md`,
  `DEMO_SCRIPT.md` and `RCA-001.md`** are written by the milestones that produce their content.
- **CI has not run on GitHub.** The workflow was validated locally (YAML parsed, every step run
  by hand through `test.sh` and `scripts/audit.sh`). It is confirmed green at the first publish,
  which only happens when Brandon's prompt says to push.
- **The banned-terms list is empty.** `docs/private/banned-terms.txt` exists and is git-ignored;
  `scripts/audit.sh` fails closed until Brandon fills it in.
- **`dev.sh` Ctrl+C handling is only verifiable from a terminal or a launcher that leaves SIGINT
  at its default.** A background job started from a non-interactive shell ignores SIGINT by
  design; SIGTERM cleanup and SIGINT through a Python launcher were both verified.
