# ADR-0003: One handler chain for every order source

Status: draft (M1, 2026-12-10). Finalized in M5.

## Context

Web checkout, EDI 850 documents and agent-prepared carts all become orders. The specification
makes one pipeline for all three the central design point and asks it to follow the documented
extension model of the commerce platform the POC is modeled on: a handler base class, an `Order`
property, a link to the next handler, continue by calling the next one, stop by returning. That
model is synchronous in the platform; our handlers call the ERP, so they do I/O. Modeled on public
documentation of Optimizely Configured Commerce; not affiliated with Optimizely.

## Decision

`src/Domain/Handlers` holds `IHandler<TParameter, TResult>`, `HandlerBase<TParameter, TResult>`
and `HandlerChainBuilder`, exactly as the specification's §5.5 lists them, with one deliberate
difference: `ExecuteAsync` and `NextAsync` are asynchronous and take a `CancellationToken`.
`HandlerChainBuilder.Build` takes the handlers as an `IEnumerable`, sorts them by ascending
`Order`, links each `NextHandler` to the following one, returns the first and rejects duplicate
orders. The Api registers every handler as transient and builds a fresh chain per request; the
Domain project knows nothing about dependency injection. The base `SubmitOrder` chain is
`ValidateCart` (500), `RepriceFromErp` (600), `ApplyPoRules` (700), `PersistOrder` (800),
`EnqueueOutbox` (900); `src/Api/Extensions/RequireJobNameForLakeside` (650) proves a rule can be
added by registration alone.

## Consequences

- Async is the only semantic difference from the platform model. A reader who knows the platform
  recognises the shape immediately; a reader who does not sees an ordinary chain of
  responsibility.
- Numeric gaps between orders leave room for extensions without renumbering, and a duplicate
  order is an error rather than an arbitrary tie-break.
- Handlers are stateless; the parameter and result objects carry everything, which keeps them
  trivially testable in isolation with a stub next handler.
- `NextAsync` and `Build` were planned as the two HAND-WRITTEN zones: the interface, docs and
  failing tests were committed first. Brandon waived the rule for M1 on 2026-12-10 (a demo-only
  POC on a three-day tier) and the bodies were written by the tool against those tests; see
  `docs/DECISIONS.md`.

## Alternatives rejected

- **A MediatR-style pipeline or ASP.NET Core middleware for orders.** Both would hide the
  `Order` and `NextHandler` vocabulary the demo is meant to show.
- **Synchronous handlers with blocking ERP calls.** Faithful to the platform, hostile to the
  thread pool and to cancellation.
- **A list of steps executed by a loop instead of a linked chain.** Simpler, but a handler could
  no longer break the chain by returning, which is the documented extension behaviour.
