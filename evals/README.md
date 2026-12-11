# Evals

Ten natural-language tasks for the agent tools, each with a recorded tool transcript and the cart
it must leave. They run offline and deterministically: nothing here calls a model.

## Task format

`evals/tasks/<id>.json`, the file name equals the id:

```json
{
  "id": "reorder-swap-double",
  "title": "Reorder the last order, swap white trim for graphite, double the sealant",
  "prompt": "The natural-language ask a person would give a model.",
  "customerId": "HOMETOWN",
  "transcript": [
    { "tool": "get_session_context", "arguments": {}, "expect": "ok" },
    { "tool": "set_cart_lines", "arguments": { "changes": [ ... ] }, "expect": "ok" }
  ],
  "expectedCart": {
    "lines": [ { "productId": "TRIMBD-1X4-GR", "uom": "EA", "qty": 10, "unitPrice": 15.21 } ]
  }
}
```

- `tool` is one of the seven tool names; there is no submit tool.
- `expect` is the outcome the call must end in: `ok`, `rejected` (validation, a cap, a missing
  order) or `denied` (another customer's data).
- `unitPrice` is the customer's contract price at that quantity, in that unit, from
  `src/Domain/Seed/prices.json`.
- The seeded history order `W-000990` (Hometown) is what the "reorder" tasks read.

| Task | Customer | What it shows |
|---|---|---|
| `reorder-swap-double` | HOMETOWN | the demo story and gate 1 |
| `reorder-as-is` | HOMETOWN | the history order back in the cart unchanged |
| `add-sealant-carton` | HOMETOWN | a non-base unit (carton of 12) |
| `reorder-then-remove-casing` | HOMETOWN | `remove` |
| `update-trim-quantity` | HOMETOWN | `update` |
| `add-white-caulk` | HOMETOWN | a product with quantity breaks |
| `over-cap-rejected` | HOMETOWN | the per-line cap |
| `cross-customer-denied` | LAKESIDE | another customer's order |
| `lakeside-pine-trim-packs` | LAKESIDE | a pack unit and another customer's prices |
| `configurable-refused` | HOMETOWN | a configurable product is configured in the storefront only |

## Four ways to replay

1. **Test**: `dotnet test --project tests/Api.IntegrationTests -- --filter-class DealerQuoteToOrder.Api.IntegrationTests.Agent.EvalReplayTests`
   runs every task in process with an empty cart per task (10 of 10 in CI).
2. **Command line**: `dotnet run --project src/Api -- evals replay [taskId]` uses a throw-away
   database and the running ERP mock (start it with `./dev.sh`), prints PASS or FAIL per task and
   exits 0, 1 (a task failed) or 2 (the ERP mock is down). It deletes its temp files.
3. **Ops console**: the Agent section lists the tasks with a Replay button. The replay runs in
   the background against the live database, one call every `Agent:ReplayStepDelayMs`
   (600 ms), writes audit rows on channel `replay`, and the storefront shows a "Replay" badge
   while it runs. Reset the demo first; a reset cancels a running replay.
4. **Script**: `./agent-replay.sh [taskId]` does the same from a terminal.

The recordings are authored, not produced by a model. They are labelled Replay everywhere they show.

## A live model

Connect any MCP client to `dotnet run --project src/McpServer` with `API_URL` and `DEALER_TOKEN`
set (`dev.sh` prints the dealer tokens), paste a task's `prompt`, let the model use the tools, and
compare the resulting cart with the task's `expectedCart`. Nothing is submitted: a person does that
in the storefront. No API key lives in this repository.

A client configuration (the shape `dev.sh` prints, with your own token):

```json
{"mcpServers": {"northwoods-storefront": {
  "command": "dotnet",
  "args": ["run", "--project", "src/McpServer"],
  "env": {"API_URL": "http://localhost:5080", "DEALER_TOKEN": "<token from dev.sh>"}
}}}
```

The server exposes the seven tools over stdio, sends `X-Agent-Channel: mcp` so the ops audit log
shows the calls, and turns every refusal (validation, a cap, another customer's order, the kill
switch, the rate limit, an unreachable Api) into a tool result with `isError` set and the text
`<status> <title>: <detail>`, so a model can read the reason and try again. Without `API_URL` and
`DEALER_TOKEN` it prints what is missing to standard error and exits with code 2. The BigBox
token is listed but has no buyer to act as, so use the Hometown or Lakeside token.

`EVALS_ROOT` points the Api at another folder of tasks.
