# ADR-0002: SQLite outbox instead of a message broker

Status: accepted (M5, 2026-12-11). Drafted in M1 (2026-12-10). M2 moved dispatch from the submit
request to a background service with backoff, dead-letter and resumable steps (ADR-0007).

## Context

Every order, whatever its source, must reach the ERP exactly once even though the ERP mock
documents no server-side dedupe and the demo runs offline on one laptop. The specification asks
for an order pipeline that web, EDI and agent orders share, with retries, a dead-letter queue and
an ops console that shows the integration log.

## Decision

The last handler in the submit chain, `EnqueueOutbox`, writes an outbox row in the same SQLite
transaction as the order. A dispatcher reads the outbox and talks to the ERP. In M1 the submit
request runs the dispatcher inline, so the response already carries the ERP order number; M2 moves
dispatch to a hosted background service with retries, dead-lettering and chaos tests. The outbox
row records per-line progress so a dispatch can resume after a failure without repeating a
transaction the ERP has already accepted (ADR-0007).

## Consequences

- Order persistence and the promise to deliver it are one atomic write; there is no window in
  which an order exists without an outbox entry.
- The same table drives the ops console's outbox and dead-letter views, so the demo can show the
  queue without extra infrastructure.
- A single-writer SQLite file is enough for one laptop and one dispatcher. It is not a
  multi-instance design; `docs/AZURE_MAPPING.md` keeps the outbox table, moves the dispatcher
  out of the web process and names the queue that joins more than one consumer.

## Alternatives rejected

- **A message broker** (RabbitMQ, Azure Service Bus). Correct in production, but it adds a process
  to install, run and reset, and the demo gains nothing from it.
- **Call the ERP directly from the request and persist afterwards.** A crash between the ERP call
  and the local write loses the link to the ERP order; the outbox exists to make that impossible.

## Finalized in M5

The outbox table is still the source of truth. What changed after M1 is where dispatch runs: since
M2 the submit answers `202 Queued` and `OutboxDispatcherService` (`src/Api/Outbox`, a
`BackgroundService`) drains due rows, so the request no longer waits for the ERP. `EnqueueOutbox`
(`src/Api/Handlers/EnqueueOutbox.cs`) still writes the row in the order's transaction, started by
`PersistOrder`. `OutboxDispatcher` claims a row with a conditional update, records each step
(`OutboxStep`: head, lines, `ConfirmSent`, `Confirmed`), backs off from 2 s to 30 s, dead-letters
the order after five attempts and lets ops retry from the console. A stale `Dispatching` row is
taken over after 60 s. EDI and agent orders use the same row. The database is SQLite in WAL mode;
the single-instance limit stands and is a known gap (`docs/KNOWN_GAPS.md`).
