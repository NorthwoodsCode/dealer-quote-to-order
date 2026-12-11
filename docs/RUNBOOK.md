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
