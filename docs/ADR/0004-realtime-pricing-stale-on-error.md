# ADR-0004: Real-time pricing with stale-on-error

Status: draft (M1, 2026-12-10). Finalized in M5. M2 added the short TTL cache (`source: cache`), the per-call time budgets and the ERP circuit breaker.

## Context

Prices are per customer, unit of measure and quantity and belong to the ERP. The storefront shows
them on the catalog, the product page, the configurator and the cart, and the submit chain
re-prices every line before persisting an order. The ERP can be slow or down; the demo has chaos
controls to make it so. The specification forbids inventing a price and asks each price result for
a `source` of `live`, `cache` or `stale` and an `asOf` time.

## Decision

`IErpClient` is the only code that speaks the ERP wire format. `POST /api/v1/realtimepricing`
calls it through the standard resilience pipeline (`Microsoft.Extensions.Http.Resilience`: retry,
timeout, circuit breaker) and stores every successful answer in a price cache table keyed by
customer, product, unit and quantity. On a failure the last cached answer is returned with
`source: stale` and its original `asOf`; with nothing cached the call answers 503 `ErpUnavailable`.
In M1 `source` is `live` or `stale`; `cache` arrives with M2's short TTL cache. `RepriceFromErp`
uses the same path: a stale price marks the order `priceConfirmedAtDispatch` so the dispatcher
confirms it against the ERP later; no cached price fails the submit with 503.

## Consequences

- The UI can tell the user where a number came from, which is the demo's honesty rule applied to
  prices.
- A down ERP degrades the storefront to last-known prices instead of blank cards, and the order
  record says so.
- The cache is per customer, so a HOMETOWN price can never leak to LAKESIDE.
- Order lines are priced twice, once for display and once at submit, so a price that changed in
  between is caught before persistence.

## Alternatives rejected

- **Seed prices served directly by the Api.** Fast and simple, but it removes the ERP from the
  story the POC exists to tell.
- **Fail every price call when the ERP is down.** Honest but useless for a dealer who needs to
  finish an order; stale-with-a-label is what the platform model does too.
- **Guess from the list price.** Forbidden by the specification: the Api never invents a price.
