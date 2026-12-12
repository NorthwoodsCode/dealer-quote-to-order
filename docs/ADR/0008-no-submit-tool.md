# ADR-0008: No submit tool for agents

Status: accepted (M4, 2026-12-11). Numbered 0008 because ADR-0005 is preview mode.

## Context

The agent lane exposes storefront capabilities to language-model agents over MCP (a server process
an external client connects to) and over WebMCP (tools the storefront page registers in the
browser). The threat model in `docs/AGENT_SAFETY.md` names prompt injection through product text,
over-ordering, cross-tenant leakage and runaway loops. In B2B purchasing the person who submits the
order is the control point: the PO number, the approval and the liability are theirs. A tool that
places orders would turn any of those threats into a purchase.

## Decision

Agents get seven tools: six read-only (`get_session_context`, `search_products`,
`get_price_and_availability`, `get_cart`, `list_recent_orders`, `get_order_status`) and one
consequential (`set_cart_lines`). There is no submit tool and none is planned. An agent prepares a
cart; the cart carries an agent-prepared mark; the storefront shows "Agent-prepared cart: review
before submitting." and a person submits it through the ordinary checkout, so the order goes through
the one handler chain with `source: agent`. Every tool call is scoped to one customer, validated,
capped (quantity per line, lines per cart, calls per minute), subject to the operator's kill switch
and written to the audit log; catalog text returned to agents is flagged as untrusted content. The
dealer token an MCP client holds reaches only the agent routes, so the boundary holds for the
credential as well as for the tool surface.

## Consequences

- The agent beat of the demo ends on a cart by design, and the audit log plus `source: agent` on the
  order are the evidence of what the agent did and what the person did.
- One pipeline still serves every order source: an agent-prepared cart is submitted the same way as
  a browser cart, so the chain's rules (PO number, Lakeside job name, ERP repricing) apply unchanged.
- No model runs inside the repository. A live run needs an external MCP client with the dealer
  token; the offline fallback replays an authored transcript and is labelled "Replay".
- The kill switch is one column read on every call, so switching the lane off needs no restart.

## Alternatives rejected

- **A submit tool behind a confirmation prompt.** The confirmation would live in the client we do
  not control; a client that auto-approves, or an injected instruction that claims approval, places
  the order.
- **A draft-order status the agent creates and a person approves.** It duplicates what the cart
  already is and adds a state to the order lifecycle for no new safety.
- **A spending cap instead of no submit.** A cap is a policy an injected prompt can stay under; the
  absence of the tool is a boundary.
