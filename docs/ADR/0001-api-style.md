# ADR-0001: Minimal APIs for the storefront Api

Status: accepted (M0, 2026-12-10). Finalized in M5.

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
