# ADR-0007: Resumable dispatch to a non-deduplicating ERP

Status: accepted (M2, 2026-12-11).

## Context

The ERP mock, like the platform it models, does not deduplicate. A call can succeed at the ERP and
still look like a failure to us (a lost response, `timeoutAfterCommit`). If a retry repeats the call it
makes a second batch or a second order. See RCA-001.

## Decision

The submit stores the order and an outbox row and answers `202 Queued`. A background service
delivers the row in steps and records each one: batch head, each line, `ConfirmSent`, `Confirmed`.
Before it creates anything it asks the ERP what already exists for the web order number
(`MockLstBatchHeadByRef`), adopts an open or confirmed batch, adopts lines whose `CUOR` is
`<web order>/<line>`, and reads the batch status before repeating Confirm. Failures back off and
after the configured attempts the row is `Failed` and the order `DeadLettered`; ops can retry it.

## Consequences

- Any process can stop between any two ERP calls and the next attempt finishes the same batch
  (`ResumeAtEveryStepTests`).
- Each resume costs one or two extra read calls.
- Correctness depends on the web order number and line references reaching the ERP; both are sent.

## Alternatives rejected

- ERP-side dedupe: the ERP does not offer it and we do not own it.
- A fresh batch per attempt: this is the defect, and leaves orphan batches.
- Synchronous submit: ties the buyer's request to ERP latency and outages (see ADR-0002).
