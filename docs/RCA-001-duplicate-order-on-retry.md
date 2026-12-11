# RCA-001: Duplicate order after a lost Confirm response

Status: closed by the resumable dispatcher (ADR-0007). This is a reproduction in the demo
environment with synthetic data, not a production incident; pre-fix mode exists to show the defect class.

## Timeline (reproduced by `TimeoutAfterCommitTests`)

1. A two-line order is submitted and queued.
2. Chaos `timeoutAfterCommit` is set. The dispatcher creates a batch, adds both lines and sends
   Confirm. The ERP creates the order and the response is lost (504).
3. The row backs off and is retried. With `Demo:NaiveRetry` on, the retry restarts from
   `AddBatchHead`.
4. The ERP snapshot then holds 2 batches and 2 confirmed orders for the one web order number
   (`G3_RCA_001_reproduction_with_pre_fix_mode_the_same_scenario_leaves_two_orders_in_the_ERP`).
   With the fix it holds 1 and 1 (`G3_With_the_Confirm_response_lost_...`).

## Impact

The dealer would be shipped and invoiced twice for one order.

## Root cause

A retry assumed a failed call had no effect. At the ERP a timeout after commit and a failure
before commit look the same to the caller, and the ERP does not deduplicate.

## Five whys

1. Why two orders? The retry created a second batch and confirmed it.
2. Why a second batch? The retry restarted from the first step.
3. Why restart? Progress was not trusted or not consulted; the ERP was never asked what existed.
4. Why not asked? The first design treated delivery as one operation to repeat.
5. Why? Idempotency was assumed to be someone else's job, but the ERP offers none.

## Fix

Resume from the ERP's own state: look up by reference, adopt batch and lines, read status before
Confirm (ADR-0007).

## Detection

The integration log shows two `AddBatchHead` rows under one trace id; the outbox view shows the
`NaiveRetry` event in the order timeline; the ERP orders snapshot shows two entries for one
`CUOR`.

## Prevention

`ResumeAtEveryStepTests` cut dispatch after every ERP call and lose every response; the
fixed-mode G3 test fails if a second order ever appears.
