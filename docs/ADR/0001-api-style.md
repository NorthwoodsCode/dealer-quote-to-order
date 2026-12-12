# ADR-0001: Minimal APIs for the storefront Api

Status: accepted (M5, 2026-12-11). Drafted and accepted in M0 (2026-12-10).

## Context

The specification allows controllers or minimal APIs and asks for the choice to be recorded.
The Api is small, every route is specified in `contracts/storefront.openapi.yaml` first, and
every route gets an integration test. The people reading this code are interviewers and the
author, not a large team.

## Decision

Minimal APIs. Each route family is a static class with a `Map*` extension method
(`src/Api/Endpoints`), handlers return typed results (`Results<Ok<T>, ProblemHttpResult>`), and
cross-cutting behaviour is middleware: security headers, anti-forgery, authentication,
authorization, problem details.

## Consequences

- Routes read top to bottom in one file per family, next to their request and response records.
- Typed results make the contract visible in C#: a handler that can answer 201, 400 or 404 says so
  in its signature.
- Validation is explicit in the handler (the sign-in request is one field). If the surface grows
  past a few request shapes in M1, a validation filter replaces the hand-written checks.
- Filters and route groups cover what controller attributes and base classes would have covered
  (`/api/v1/ops` is one group with one authorization policy).

## Alternatives rejected

- **Controllers.** Attribute routing and model binding conventions are familiar, but they pull in
  MVC's filter pipeline and model-state plumbing for a dozen routes, and the contract-first
  workflow gains nothing from them.
- **A code-first OpenAPI generator.** The contract is hand-written and is the source of truth;
  generating it from code would invert that.

## Finalized in M5

Confirmed as built. Every route family is still a static `Map*` class in `src/Api/Endpoints`
(`Program.cs` calls the twelve `Map*` extensions), handlers return typed results, and errors are
`application/problem+json` with a `traceId` (`src/Api/Http/ProblemDetailsConfiguration.cs`). The
contract stayed the source of truth: `contracts/storefront.openapi.yaml` grew through v0.6.0 over
M1 to M4 (the agent, EDI and ops routes), always edited before the code. The validation
filter the Consequences mention was never needed: validation is still explicit in each handler
(for example `OrderEndpoints`, `CartEndpoints`, `PricingEndpoints`), now with field-level problem
documents. Route groups carry the authorization policy (`/api/v1/ops`, `/api/v1/edi` use
`Policies.Ops`; `/api/v1/agent` requires authentication). Nothing else changed.
