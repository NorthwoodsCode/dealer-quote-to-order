# ADR-0009: The contract price governs inside the tolerance, per partner

Status: accepted (2026-12-18).

## Context

A partner's profile carries a price tolerance and an action for lines beyond it (ADR-0006,
`docs/DECISIONS.md` "Price variance"). Inside the tolerance the 855 accepted the PO price as
written, while the order chain repriced the line at the contract price and the 810 billed that. The
reconciliation (`GET /api/v1/ops/edi/reconciliation`) made the disagreement visible: on the demo
partner's price-variance order one line is acknowledged at $19.80 and invoiced at $19.47. The
tolerance had been doing two jobs, deciding whether a line needs review and, by accident, what the
855 promised.

## Decision

The tolerance governs review; the contract governs the price. A profile field,
`withinTolerancePrice`, says which unit price the 855 acknowledges for a line inside the tolerance:
`contract` (855 `IP` at the contract price, the price the order and the invoice carry) or `po` (855
`IA` at the PO price, the earlier behaviour). A profile that leaves the field out means `contract`.
The variance row for such a line stays `accepted` with the same percentage and dollar impact.

`BIGBOX`, the committed demo partner, is pinned to `po` so its golden 855 and the demo's $9.90
reconciliation line stand. The partner summary the API returns does not carry the field.

## Consequences

- A new partner gets agreeing documents by default; the one-line pin on `BIGBOX` is the only
  place the old behaviour survives, and the demo script names it.
- `LineMapper` has one more branch and the profile one more validated field; the 855 writer, the
  order chain and the invoice are untouched because they already used the mapped price, the ERP
  price and the order's price respectively.
- The certification scenarios do not exercise a line inside the tolerance, so the proof is an
  integration test on a fourth test partner (`CONTRACTPART`) and the mapper's unit tests.
