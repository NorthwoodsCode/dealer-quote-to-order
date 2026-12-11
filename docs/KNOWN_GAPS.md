# Known gaps

Work that is out of scope for the milestones merged so far, listed here instead of as TODO
comments (operating rule 6). Each line says which milestone closes it, or that it needs a decision.

## After M1P

- **The preview does not run the order chain or the LAKESIDE extension.** It checks PO, job name
  and notes lengths and stores the order. A LAKESIDE buyer can submit without a job name in
  preview; the full version enforces it. The labels say the submission is simulated.
- **Lighthouse is not run by the tool.** Brandon runs it by hand against the published URL and the
  scores go in `docs/walkthrough/M1P.md`.
- **The live-URL gate items wait for publishing.** The Pages URL, the first green `pages.yml` run,
  the phone check and the CI `preview` job cannot be confirmed before the first push and deploy.
- **The Pages URL is not in the README yet.** It is added after the first publish. The QR code in
  `docs/preview-qr.svg` encodes the URL the repository name implies and must be regenerated if the
  published URL differs.
- **The WebAssembly bundle is large and unoptimized.** Without the `wasm-tools` workload the
  publish is not ahead-of-time compiled or size-trimmed (about 12 MB including compressed twins);
  it loads on the first call into the rules (a signed-in catalog or product page price, or the
  configurator) and is then kept by the service worker.
- **The signed-in catalog loads the WebAssembly runtime.** The planned check said the catalog and
  cart never fetch it. The catalog shows per-customer prices, and prices come from the C# rules, so
  a signed-in catalog visit loads the runtime once; browsing signed out and opening the cart do
  not (a quantity change on a configured cart line does), and the signed-out catalog plus the empty
  cart is what the preview spec asserts. Brandon decides whether this stands or the catalog skips
  prices in preview; the alternative, contract prices in TypeScript, would duplicate a rule.
- **Preview data lives in one browser.** Orders, cart and session are in `localStorage`; clearing
  site data or switching browsers starts again from `P-000001`.
- **A deploy while a preview tab is open can strand that tab.** The new service worker takes
  over at once and drops the previous cache; a tab still running the old build then fetches
  fingerprinted runtime files that no longer exist until it is reloaded. Nothing prompts the
  reload. A production storefront would show an update prompt instead.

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
