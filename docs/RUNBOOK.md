# Runbook

Ops routes need the ops user's session or the admin bearer token; the ops console calls the same routes.

## ERP slow

- Symptom: prices and availability answer `stale` or `cache`; integration log rows with outcome `timeout`.
- Look: `GET /api/v1/ops/integration-log?outcome=timeout`, `GET /api/v1/ops/chaos`.
- Do: if chaos latency is set, `PUT /api/v1/ops/chaos {"latencyMs":0}`. Otherwise wait; reads give up after 800 ms and fall back to the cache.
- Verify: a price request answers `live` again and new log rows are `ok`.

## ERP down

- Symptom: submits answer `202 Queued` and stay Queued; breaker open; log outcome `unavailable`.
- Look: integration log, `GET /api/v1/ops/outbox?status=Pending`.
- Do: restore the ERP (or `PUT /api/v1/ops/chaos {"down":false}`). Rows retry on their own with backoff. Note: a down mock also refuses `/oauth/token`, so with no cached Api token chaos cannot be cleared through the Api; restart the mock.
- Verify: pending rows reach Done, orders become Submitted, one ERP order each.

## Order stuck

- Symptom: an order stays Queued with no new timeline events.
- Look: `GET /api/v1/ops/outbox` for the row (status, step, attempts, next attempt); the order timeline.
- Do: a Dispatching row older than the stale lock (60 s) is picked up again. Otherwise `POST /api/v1/ops/outbox/{id}/retry`.
- Verify: the row reaches Done; `GET /api/v1/ops/erp-orders` shows one order for the web order number.

## Dead-letter growth

- Symptom: orders DeadLettered; outbox rows Failed.
- Look: `GET /api/v1/ops/outbox?status=Failed`; last error on each row. A business error (the ERP rejected the order) will not succeed on retry.
- Do: fix the cause (ERP back, bad data), then retry each row.
- Verify: rows Done; the Failed count falls.

## Price mismatch

- Symptom: a buyer's price differs from the ERP's.
- Look: the price `source` (`live`, `cache`, `stale`); the cache key is customer, ship-to, warehouse, product, UOM, currency and quantity, so a different ship-to or quantity is a different price.
- Do: a stale answer means the ERP was unreachable; check the log. After ERP recovery the next read is live.
- Verify: `source` is `live` and the amount equals what `POST /api/v1/realtimepricing` returns for the same customer, ship-to, product, UOM and quantity once the ERP answers again.

## EDI file not processed

- Symptom: a file sits in `edi/inbox/<partner>/` or has moved to `edi/inbox/<partner>/failed/`; no row for it on the ops console's EDI page.
- Look: the Api log line `EDI file <name> from <partner> could not be processed` with the exception; the file's extension (`.edi`, `.x12`, `.txt`, `.850` are watched); whether the partner has a profile in `edi/partners/`.
- Do: fix the cause, then move the file back into the inbox (a file in `failed/` is never retried on its own).
- Verify: the file moves to `processed/` and the EDI page shows the 850 with its 997.

## EDI document Rejected, Duplicate, Held or Failed

- Symptom: the EDI page shows the 850 with one of these statuses and no order, or an order without an 855.
- Look: `GET /api/v1/ops/edi/documents/{id}`: `Rejected` carries the envelope errors (wrong SE count, control numbers, missing segment, sender not the profile's) and a 997 `R`, or an 855 `RJ` when the lines could not be mapped (unknown items, a purpose other than `00`); `Duplicate` means an order or a held document already exists for that partner and PO, answered with an 855 `RJ`; `Held` means a price beyond the profile's tolerance under the `hold` action, with variance rows and no 855; `Failed` carries the chain's errors (ERP down, unknown ship-to, PO number over 20 characters) and a 997 only.
- Do: `Rejected` is the partner's to fix and resend. `Duplicate` needs nothing. `Held` has no release action yet (`docs/KNOWN_GAPS.md`). `Failed` because the ERP was down: bring the ERP back and drop the file again; a `Failed` document does not count as a duplicate.
- Verify: the new document is `Ordered` with its 855 and a web order number.

## Agent tools refused

- Symptom: every agent tool answers 503 with the problem type `agent-tools-disabled`; the Replay buttons fail; a page with the WebMCP origin trial drops its tools.
- Look: `GET /api/v1/ops/agent/settings` (`toolsEnabled`), `GET /api/v1/ops/agent/audit?outcome=disabled`.
- Do: `PUT /api/v1/ops/agent/settings {"toolsEnabled":true}`, or the switch in the Agent section of the ops console. A 429 `agent-rate-limited` instead means one caller passed `Agent:RateLimitPerMinute` (60) within a minute: wait the seconds the detail names, or reset. A 403 from a dealer token on a route outside `/api/v1/agent` is by design.
- Verify: `GET /api/v1/agent/status` says `toolsEnabled: true` and the next call is audited `ok`.

## Replay stuck or refused

- Symptom: `POST /api/v1/ops/agent/replay` answers 409; the "Replay" badge stays on the cart page.
- Look: `GET /api/v1/agent/status` (`replay.active`, `step`, `total`); the audit log filtered on channel `replay`.
- Do: wait for the run (steps times `Agent:ReplayStepDelayMs`, 600 ms by default), or `POST /api/v1/ops/reset`, which cancels it. A replay adds to the cart, so reset before replaying the same task again.
- Verify: `replay.active` is false; the cart shows the task's expected lines under the agent-prepared banner.

## Dealer token answers 401

- Symptom: an MCP client gets 401 on every call.
- Look: `GET /api/v1/ops/agent/tokens` with the admin token and compare. The tokens change with the admin token, so a `./dev.sh` run after `.run/secrets.env` was regenerated means new tokens. The customer must have a buyer user: BigBox has none, so its token authenticates nobody.
- Do: put the current Hometown or Lakeside token in the client's configuration (`dev.sh` prints one ready to paste).
- Verify: `GET /api/v1/agent/context` with the token answers 200 with the customer.
