# Known gaps

Work that is out of scope for the milestones merged so far, listed here instead of as TODO
comments (operating rule 6). Each line says which milestone closes it, or that it needs a decision.

## After M0

- **Code coverage is not measured.** `coverlet.collector` only works with VSTest and was dropped
  when the tests moved to Microsoft.Testing.Platform. The 85 percent gate for `Domain` and `Edi`
  needs a coverage package for the new runner; proposed `Microsoft.Testing.Extensions.CodeCoverage`,
  awaiting Brandon's approval.
- **Dealer-scoped bearer tokens are not issued.** Only the admin token exists. Dealer tokens
  (HMAC-derived from the admin token, one per customer) arrive with the MCP server in M4.
- **The Api does not call MockErp.** Pricing, inventory and order submission land in M1; the
  MockErp execute endpoint, order inspection and chaos controls land in M1 and M2.
- **No simulated or concept pages exist yet.** The label component and the audit check are in
  place; the first "Simulated" surfaces (ERP status, preview backend) appear in M1 and M1P.
- **No end-to-end browser tests.** Playwright is set up in M1 with the first storefront flows.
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
