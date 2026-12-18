# Demo script

For Brandon, presenting in an interview. Two tracks over the same stack: a three-minute track of
five beats and an eight-minute track that adds the depth. Every click below was walked in a real
browser on the final UI. `tests/e2e/specs/demo-track.spec.ts` (`E2E_BROWSER_CHANNEL=chrome npm
--prefix tests/e2e test -- specs/demo-track.spec.ts`) exercises the same five beats on the same
stack and asserts their key outcomes: the option prices and the $939.00 total, the order and its
ERP confirmation, queued then delivered once, the pre-fix duplicate, the EDI price variances, the
agent-prepared cart and its audit rows. It navigates by URL and starts the replay through the
Api, so it guards the outcomes and the labels it names, not every click. Everything is synthetic: the company is the fictional
Northwoods Demo Supply, and the badge "Demo: fictional company and data" is on every page.

What the demo proves, by duty:

| Duty | Evidence you can open |
|---|---|
| E-commerce development (C#/.NET, TypeScript, React) | storefront (`web/`), Api (`src/Api`), handler chain (`src/Domain`) |
| ERP integrations | ERP adapter with timeouts, retry, breaker, price cache, outbox, resumable dispatch (ADR-0007) |
| CPQ accuracy | configurator rules engine with explanations, price breakdown, rule tests |
| EDI onboarding | X12 library, partner profile, certification fixtures, price-variance guard |
| Customer-facing AI | guarded MCP and WebMCP tools, audit log, evals, no submit tool (ADR-0008) |
| Production support and RCA | ops console, fault injection (chaos), `docs/RCA-001-duplicate-order-on-retry.md` |
| Quality and security | tests, CI, threat model, secret scanning, dependency audit |
| Documentation | ADRs, runbook, walkthroughs |

## Before you start

1. In a terminal in the repository: `./dev.sh`. It prints three URLs and the admin token, then stays
   in the foreground (Ctrl+C stops all three services). Leave it running in its own terminal.
2. Open a second terminal in the repository for beat 5 (`./demo-reset.sh`, `./agent-replay.sh`).
3. Prepare three windows or tabs, each at 1280 pixels wide or more:
   - **Storefront**: `http://localhost:5173/sign-in`, press **Hometown Buyer** (`buyer@hometown.demo`).
   - **Ops console**: a separate browser window or a private window (the session is a cookie, so a
     second tab of the same browser would share it): `http://localhost:5173/sign-in`, press
     **Northwoods Ops** (`ops@northwoods.demo`), then open **Ops** in the navigation.
   - **Terminal**: the second terminal, in the repository, nothing typed yet.
4. Reset to the seed data: `./demo-reset.sh` (prints a JSON line with `durationMs`), or press
   **Reset demo** in the Reset demo section at the bottom of the ops console, then **Yes, reset** in
   the dialog "Reset the demo? Orders, the cart, the logs and the chaos settings go." The reset also
   switches off every chaos setting and pre-fix mode.
5. Check the storefront: the cart is empty and **Orders** lists `W-000990` (Invoiced, the seeded
   history order the agent will reorder).

Never show the "Dealer tokens" table in the Agent section of the ops console, and keep the
terminal that ran `./dev.sh` off the screen: both show tokens. They only work on this machine, but
the habit matters.

## Three-minute track

| Beat | What | Budget |
|---|---|---|
| 1 | Configure and price a door | 40 s |
| 2 | Place the order | 30 s |
| 3 | Failure and recovery | 45 s |
| 4 | EDI | 35 s |
| 5 | Agent | 30 s |

That is 180 s with no slack for talking over the clicks; if you are behind, skip the latency step in
beat 3 and the last two clicks of beat 4. Start from a fresh reset, signed in as in "Before you
start", with the storefront window in front.

### Beat 1: configure and price (about 40 s)

| Where | Click | What appears |
|---|---|---|
| Storefront | on the home page, point at the **Order flow** strip (Configure, Price, Cart, Order, ERP simulated), then **Configure a door** | "Configure: Entry Door System", the option groups left, the door drawing and the **Order summary** (total, lead time, quantity, Add to cart) right, the Sizes table, the Bill of materials, and the Price section with the breakdown: Base list price $689.00, Contract adjustment -$55.00, Total $634.00 |
| Storefront | **Open door** under the drawing | the leaf swings open in perspective, hinges and handle with it; **Close door** swings it back |
| Storefront | **Glass**: Half-lite | row "Half-lite glass $95.00" joins the breakdown; the bill of materials gains `GLS-HALF` |
| Storefront | **Hinges**: Spring | row "Spring hinges $60.00" |
| Storefront | **Fire rating**: 20 minute | row "20-minute fire rating $150.00"; `FIRE-20-KIT` in the bill of materials; **Total $939.00** in the Order summary and the Price section; lead time 17 days; press Tab through the Bill of materials and the exploded drawing names each part |
| Storefront | **Needed on site** (under the lead time): pick a date about two weeks out | "Ready to ship <date> (17-day lead time), N days after your need-by date." in red; pick a date a month out and it reads "N days to spare."; the note under it says Simulated: calendar days, no plant calendar |
| Storefront | **Add to cart** | "Added to your cart." with a "Go to cart" link |

Talk track. The configurator is a rules engine in `src/Domain`, not form validation: the same
rules run in the Api and, compiled to WebAssembly, in the browser preview. Every line of the price
is explained, and the contract adjustment is this customer's price list, so the number is the one
that will be quoted to the ERP. That is the CPQ accuracy duty, and the rule tests are the evidence.

If it goes wrong. The Price section is missing, or a red problem message shows above the results:
the ERP mock is down or has chaos left on; run `./demo-reset.sh` and reload. A violation message appears (you chose Fire rating
before Spring hinges): press its **Fix** button to jump to the control, choose Spring, and the
message clears. Out of time: skip the glass and hinge
clicks and go to **Add to cart**.

### Beat 2: order (about 30 s)

| Where | Click | What appears |
|---|---|---|
| Storefront | **Go to cart** | "Your cart" with the line "Entry Door System (configurable)", "36 x 80 steel, right-hand inswing" on the left and the **Order summary** with the Checkout form on the right |
| Storefront | look at **Delivery** in the Order summary | "Earliest ship date <date>, set by the 17-day lead time of Entry Door System (configurable)." and the need-by date you typed, with the same verdict |
| Storefront | **PO number**: type `PO-1001` | |
| Storefront | **Place order** | the order page "Order W-000001", status **Submitted**, "ERP order CO000001" |
| Storefront | look at the **Timeline** | the stepper reads "Confirmed by the ERP" with every node done; the table below: Queued, AddBatchHead, AddBatchLine, Confirm, all with the same Trace id |

Talk track. The cart became an order through one handler chain that every order source uses: web,
EDI and agent. The Api wrote the order and an outbox row in one transaction, and a background
dispatcher delivered it to the ERP in recorded steps. The timeline is that outbox, and the trace id
ties each ERP call to this request. That is the e-commerce and ERP integration duty.

If it goes wrong. The order stays **Queued**: the ERP mock has chaos on or is down; open the ops
console, clear the Chaos controls (or `./demo-reset.sh`) and the order turns **Submitted** within a
few seconds. Place order shows "Enter a PO number." under the PO number field: type one of 20
characters or fewer. Nothing at all happens: `./demo-reset.sh`, sign in again if asked, and redo
beats 1 and 2.

### Beat 3: failure and recovery (about 45 s)

Work in the ops window, with the storefront window beside it.

| Where | Click | What appears |
|---|---|---|
| Ops | Chaos controls: **Preset: ERP slow** | "Chaos settings applied."; the banner "Chaos on: 3000 ms latency" at the top and the tile "Chaos: on" |
| Storefront | open **Products**, **View product** on "Steel Entry Door 36 x 80 Six-Panel" (or go to `/products/DR-ST-36-80-6P`) | the price line appears at once, with "Price as of HH:MM (cached)" and the tag "ERP: simulated"; a slow ERP does not slow the page |
| Ops | **Preset: ERP down** | "Chaos settings applied."; the banner reads "Chaos on: ERP down" |
| Storefront | **Add to cart**, **Go to cart**, **PO number** `PO-4001`, **Place order** | order page "Order W-000002", status **Queued**, "Queued: waiting for the ERP"; the stepper's current node pulses and the timeline says "Attempt 1 of 5 failed: The ERP answered HTTP 503." |
| Ops | look at the tiles and the **Outbox** section | "Outbox pending: 1"; W-000002 as **Pending**, attempts `1/5`, last error "The ERP answered HTTP 503." |
| Ops | **Clear chaos** in the banner | the banner goes; within a few seconds the storefront order page turns **Submitted** with "ERP order CO000002" |
| Ops | look at the **ERP** section | "2 batches, 2 confirmed orders", one row for W-000002 |
| Ops | Pre-fix mode: tick **Pre-fix mode (Demo:NaiveRetry): restart from AddBatchHead on every retry** | the box stays ticked |
| Ops | **Preset: lose the ERP response** | "Chaos settings applied."; the banner reads "Chaos on: next Confirm response lost" |
| Storefront | **Products** door again, **Add to cart**, **Go to cart**, **PO number** `PO-4002`, **Place order** | "Order W-000003"; the stepper marks the retried node; the timeline shows "Attempt 1 of 5 failed: The ERP answered HTTP 504.", then **NaiveRetry** ("restarting from AddBatchHead"), a second AddBatchHead, then Confirm |
| Ops | look at the **ERP** section | "4 batches, 4 confirmed orders" and two rows with customer reference W-000003: the duplicate |

Say the duplicate out loud, then open `docs/RCA-001-duplicate-order-on-retry.md`: root cause (a
retry assumed a failed call had no effect), the five whys and the fix.

Talk track. With the ERP down the order is accepted and waits as Queued; the outbox retries with
backoff and delivers exactly one ERP order when the ERP returns. Then the sharp case: the ERP
confirms the order and the response is lost. A naive retry starts over and ships twice; that is
RCA-001, reproduced on purpose with pre-fix mode. With the mode off (the default), the dispatcher
asks the ERP what already exists and resumes, so there is one order (ADR-0007). That is production
support and RCA, and the ERP integration duty at its hardest.

If it goes wrong. The order never leaves Queued after **Clear chaos**: press **Retry** on
its Outbox row (the row waits for its next attempt; Retry skips the wait). Chaos controls show a
validation message: Latency is 0 to 60000 and the error rate 0 to 1. The ERP section shows no
duplicate: pre-fix mode was not ticked before the order was placed, or the lost-response box was
not applied; reset (`./demo-reset.sh`) and redo only the last four rows with the door and
`PO-4002`. Out of time: stop after "2 batches, 2 confirmed orders" and show RCA-001 instead.
Always finish by unticking **Pre-fix mode** or resetting; the mode survives until a reset.

### Beat 4: EDI (about 35 s)

| Where | Click | What appears |
|---|---|---|
| Ops | **EDI documents, inbox drop and price variance report** (the link at the top of the ops console; the **EDI** entry in the navigation is the playground, not this page) | "EDI documents", the filters, "Drop a fixture" |
| Ops | Drop a fixture: **Fixture** `price-variance`, **Drop fixture** | "Dropped ...-price-variance.edi into the BIGBOX inbox." Within a second or two the table gains an inbound 850 (PO 4500012348) with status **Ordered**, an outbound 997 and an outbound 855, and an order number |
| Ops | **Open 850 document** on the inbound 850 row (the link in the Type column, `850`) | raw X12 on the left, the parsed segments, "Envelope validation accepted", and under Mapping the three lines: two **price-changed (IP)** at the contract price (+$56.40 and +$80.00) and one **accepted (IA)** within tolerance |
| Ops | follow **outbound 997** and **outbound 855** under Related documents (optional) | the acknowledgments, "997 A" and "855 AC, 3 lines" |
| Ops | **Order W-000004** (the link near the top of the document page) | the order page: Source "EDI 850 from BIGBOX", lines at contract prices ($14.70, $19.47, $408.00), Total $3,098.10 |
| Ops | **Back to the EDI documents** (the link at the bottom of the document page), scroll to **Price variance report** | three rows for PO 4500012348 with "Total impact for BIGBOX: +$146.30" |
| Ops | scroll on to **Acknowledged against invoiced** | three **pending** rows for the same PO: line 2 was acknowledged at $19.80 and the order carries $19.47; nothing is summed until the invoice exists |

The order number is `W-000004` when you run the beats in order on a fresh reset; after a reset in
the middle it is `W-000001`. Read the number from the row.

Talk track. A trading partner drops an X12 850 into an inbox folder. The library validates the
envelope, answers with a 997, maps the lines through the partner's profile and item cross-reference,
and places the order through the same handler chain as the web order. The partner sent prices that
differ from the contract; the guard applies the profile's action (here, accept at the contract
price), reports the dollar impact on the 855 and in the report. Onboarding a second partner is a
profile and a cross-reference, which `edi certify` proves with seven scenarios. That is the EDI duty.

If it goes wrong. No row after five seconds: the watcher only reads `.edi`, `.x12`, `.txt` and
`.850` files in `edi/inbox/BIGBOX/`; check the confirmation line, then drop the fixture again
(runbook: "EDI file not processed"). The row says **Duplicate**: that fixture was already dropped
since the last reset; reset, or drop `clean` instead. The row says **Failed**: the ERP was down
while it processed (runbook: "EDI document Rejected, Duplicate, Held or Failed"); clear chaos and
drop it again.

### Beat 5: agent (about 30 s)

Reset first so the reorder starts from the seeded history: `./demo-reset.sh` in the terminal. Put
the storefront window on **Cart** (the page must be open before the run starts: the badge lasts
about five seconds). Then, in the terminal, run `./agent-replay.sh` and switch to the storefront.

| Where | Click | What appears |
|---|---|---|
| Terminal | `./agent-replay.sh` | "Replaying 'reorder-swap-double' for HOMETOWN (7 tool calls, channel replay).", then `step 0 of 7` up to `step 7 of 7` (the script polls, so a middle step can be skipped), then "Replay of reorder-swap-double finished. Open the storefront cart as the customer, or the Agent section of the ops page, to see the result." |
| Storefront | the **Cart** page, while it runs | the badge "Replay" with "Reorder the last order, swap white trim for graphite, double the sealant: step N of 7" |
| Storefront | the **Cart** page, when it finishes | the banner "Agent-prepared cart: review before submitting." over Trim Board 1x4 Graphite (10 at $15.21), Exterior Sealant Clear (12 at $8.82) and Door Casing 2in Pine (4 at $7.54) |
| Ops | reload **Ops**, the **Agent** section, the **Audit log** table | seven rows on channel `replay`, all `ok`: get_session_context, list_recent_orders, get_order_status, search_products, get_price_and_availability, set_cart_lines, get_cart |

Talk track. The agent has seven tools, scoped to one dealer, capped on quantities and calls, and a
kill switch; none of them submits an order. It prepared a cart, every call is in the audit log, and
the person on this page decides whether to press Place order. This is a recorded run: no model
runs in the demo, the transcript replays under a "Replay" badge, and that replay is also the
offline fallback. A live model connects through the MCP configuration that `./dev.sh` prints
(`docs/AGENT_SAFETY.md`). That is the customer-facing AI duty, done with guardrails.

If it goes wrong. The script answers "a replay is already running" (HTTP 409): wait five seconds
or run `./demo-reset.sh`, which cancels it. The cart shows lines you did not expect: a replay adds to
the cart, so reset and run it again. The badge flashed by before you looked: that is normal; the
banner and the audit log are the evidence. The tools answer "disabled": the kill switch is off in
the Agent section; tick **Agent tools enabled (kill switch)**, **Save** (runbook: "Agent tools
refused").

## Eight-minute track

The five beats above (about three minutes) and six additions (about five minutes). Suggested order
for the additions, with budgets; drop from the end.

| Addition | Budget |
|---|---|
| A. Rules violations | 40 s |
| B. Two customers, two prices; the job name rule | 50 s |
| C. Trace id correlation | 40 s |
| D. EDI ship, 856 and 810 | 50 s |
| E. Kill switch | 40 s |
| F. What is real; preview mode on the tablet | 60 s |

### A. Rules violations (about 40 s)

| Where | Click | What appears |
|---|---|---|
| Storefront | **Configure a door**; **Material**: Fiberglass; **Fire rating**: 20 minute | an alert listing "A 20-minute fire rating requires a steel slab." and "A 20-minute fire rating requires spring hinges."; the Material group is outlined; **Add to cart** is disabled with "Fix the problems listed above first." |
| Storefront | **Material**: Steel; **Hinges**: Spring | both messages clear; the "20-minute fire rating" row ($150.00) is in the breakdown; **Add to cart** is enabled again |
| Storefront | **Fire rating**: None; then **Sidelites**: Left; **Sidelite width**: 12 in (optional) | Unit width grows from 38 in to 51.25 in and Rough opening width to 51.75 in. With the fire rating still on, the sidelite is refused instead: "Fire-rated units ship as a single door. Remove the sidelites." |

Talk track. The rules say why, in plain language, and block the cart instead of letting a wrong
configuration reach the ERP. The rule table is `docs/CONFIGURATOR_RULES.md`; each rule has a test.
If it goes wrong. The messages do not appear: reload the page; the rules run in the browser from the
Api's answer, so a stale tab is the usual cause.

### B. Two customers, two prices; the job name (about 50 s)

| Where | Click | What appears |
|---|---|---|
| Storefront | open `/products/DR-ST-36-80-6P`; note the price: Hometown pays $441.60 per EA | |
| Storefront | **Sign out**, **Sign in as…**, **Lakeside Buyer**, open the same product | $422.40 per EA: a different contract price for the same stock door |
| Storefront | **Add to cart**, **Go to cart**, **PO number** `PO-2001`, leave **Job name** empty, **Place order** | the form stays, **Job name** is marked invalid and the page says "LAKESIDE orders need a job name." |
| Storefront | **Job name**: `Lakeshore Office Build`, **Place order** | the order page, status **Submitted**, with the job name |

Talk track. Price lists, ship-tos and order rules are per customer data, not code: Lakeside's
account requires a job name and Hometown's does not. If it goes wrong. The price is the same for
both: you are still signed in as the first user; check the header's "Signed in as" line.

### C. Trace id correlation (about 40 s)

Use the order from beat 2 (or any order placed through the web).

| Where | Click | What appears |
|---|---|---|
| Storefront | open the order, hover a **Trace id** in the Timeline | the full 32-character id; every timeline row of the order carries the same one |
| Ops | Integration log: paste it into **Trace id** | the rows narrow to that order's ERP calls (MockLstBatchHeadByRef, AddBatchHead, AddBatchLine, Confirm), all `ok`; the **Order** column links back to it |

Talk track. The browser sends a W3C `traceparent`; the Api carries it through the handler chain
and the outbox to every ERP call, so one id finds the whole story across the storefront, the log and
the ERP. In production that id is the Application Insights operation id (`docs/AZURE_MAPPING.md`).
If it goes wrong. The filter shows nothing: copy the id from the order that was placed after the last
reset, since a reset empties the log.

### D. EDI ship: 856 and 810 (about 50 s)

Run after beat 4 (the EDI order is in the ERP section), or drop `clean` first.

| Where | Click | What appears |
|---|---|---|
| Ops | **Ops**, the **ERP** section: **Ship order CO...** on the EDI order's row | status line "Shipped by DMFL, BOL BOL000005, 3 packs. Invoice IN000001 $3,098.10. Order W-000004 is Invoiced. 856 and 810 written." after beats 1 to 4 on one reset (the bill of lading follows the ERP order number and the pack count the line count; `clean` dropped straight after a reset gives BOL000001, 2 packs and $759.36) |
| Ops | open the order, scroll to **Shipment** and **Invoice** | carrier Demo Freight Lines (DMFL), bill of lading, one 18-digit SSCC-18 label per pack, invoice number and amount |
| Ops | on the order page, the **EDI documents** link in the Source row (the EDI documents page filtered by this order) | outbound **856** and **810** rows, both **Sent** |
| Ops | on that page, scroll to **Acknowledged against invoiced** | "BIGBOX: +$9.90 net on 3 invoiced lines (1 differing, absolute $9.90), 0 pending"; the corner-post row reads acknowledged $19.80, invoiced $19.47, **differs**, +$9.90. Tick **Only differences** to keep that row alone; **Open 850 document** names it: "First difference: line 2, acknowledged $19.80, invoiced $19.47 (+$9.90 over the line)." |

Talk track. Shipping in the ERP mock triggers the outbound ship notice with GS1 SSCC-18 labels and
the invoice; the library writes both from the order's own data. The variance report's $146.30 is the
PO against the contract; the $9.90 is a different question: the 855 told the partner $19.80 for the
posts because 1.69% is inside the tolerance, and the invoice bills the contract price. Which price
should govern inside the tolerance is a decision for the pricing owner, not a bug fix, so it is a
profile setting: `withinTolerancePrice` is `contract` unless a profile says otherwise, which
acknowledges the contract price and makes the three documents agree (ADR-0009); BIGBOX is pinned
to `po` so this screen has a difference to show. If it goes wrong. No **Ship order**
button: the 850 has not been ordered yet; wait for the row to say **Ordered**.

### E. Kill switch (about 40 s)

| Where | Click | What appears |
|---|---|---|
| Ops | **Agent** section: untick **Agent tools enabled (kill switch)**, **Save** | "Agent switches saved." |
| Ops | **Replay** on "Add one carton of sealant" | the run is accepted but every step is refused: the Audit log fills with `disabled` rows whose reason reads "The operator switched the agent tools off. Ask the operator to switch them on again."; the cart does not change |
| Ops | tick the switch again, **Save** | the tools answer again |

Talk track. The kill switch is server-side and applies to every channel: the Api tools answer 503
(`agent-tools-disabled`), the MCP server relays the refusal, and a page with the WebMCP origin
trial unregisters its tools within seconds. Refusals are audited too. If it goes wrong. Always tick
the switch back before the next beat, or reset (`./demo-reset.sh` restores the settings).

### F. What is real; preview mode on the tablet (about 60 s)

| Where | Click | What appears |
|---|---|---|
| Storefront | **What is real** in the navigation | every screen with its class, then the EDI lane and Agent lane tables: the ERP, the trading partner, the model and the transcripts are **Simulated** and say so |
| Tablet | open `https://northwoodscode.github.io/dealer-quote-to-order/` (already cached, see the checklist) | the storefront runs with no server |
| Tablet | **Products**, **Configure a door**, **EDI** playground | real: the catalog, the rules (the same C# compiled to WebAssembly) and the X12 parser |
| Tablet | **Sign in as…**, add to cart, place an order | Simulated and labelled: the sign-in picker, the prices ("ERP: simulated"), the cart's checkout and the orders (`P-000001`, "Order kept in this browser; preview mode has no ERP"), the ops console |

The header's sun/moon switch flips the whole storefront between the light and the dark theme in
one click, on the laptop and on the tablet alike. **Take the tour** in the header opens the
preview's guided tour: eight stops that point at one element each while the viewer clicks; a
reviewer can follow it alone from `#/?tour=welcome`.

Talk track. Every screen is Real, Simulated or Concept, and nothing simulated is described as
working: that is how to read this demo honestly. The preview exists so a reviewer can open the
product on a phone without installing anything. If it goes wrong. The tablet shows the browser's
offline page: it has not opened the URL once on a network; use the laptop's **What is real** page
and the recording instead.

## Reset and recovery

| | **Reset demo** button (ops console) | `./demo-reset.sh` |
|---|---|---|
| What it calls | `POST /api/v1/ops/reset`, after a confirmation dialog | the same route, with the admin token from `.run/secrets.env` |
| What it clears | orders (back to the seeded `W-000990`), carts, outbox, integration log, agent audit, EDI documents, the EDI inbox and outbox folders, price and inventory caches, chaos settings, pre-fix mode, a running replay | the same |
| Time | the page prints "Reset in N ms." with a count per table | the JSON line has `durationMs`; measured 426 ms on the demo laptop |
| When | you are already in the ops window | the stack is wedged enough that the UI is not usable, or you are in the terminal |

Sessions survive a reset (they are cookies), so you stay signed in. If a service is stuck, press
Ctrl+C in the `./dev.sh` terminal (it stops all three) and start it again; cold start measured 13.5
s to the three URLs with the build outputs warm. If the ERP mock is down by chaos, untick **ERP
down** and **Apply**: the chaos route is exempt from the fault and the Api reuses its cached token.
A reset while the ERP calls fail still succeeds locally but skips the mock's reset, so the mock's
chaos stays; clear it from the Chaos controls. Restart `./dev.sh` only if Apply itself fails (the
cached token has expired, and a down mock refuses its token endpoint too).

The runbook entries (`docs/RUNBOOK.md`) by name: "ERP slow", "ERP down", "Order stuck", "Dead-letter
growth", "Price mismatch", "EDI file not processed", "EDI document Rejected, Duplicate, Held or
Failed", "Agent tools refused", "Replay stuck or refused", "Dealer token answers 401".

## Pre-flight checklist

- [ ] Laptop charged and on power; sleep and screen lock off.
- [ ] Display adapter tested with the room's screen at the resolution you will present.
- [ ] Full mode started with `./dev.sh` and reset with `./demo-reset.sh`; the three windows prepared.
- [ ] A run with the network off passed: the stack needs no network once `./setup.sh` has run.
- [ ] The tablet opened the preview URL once on a network, so its service worker is cached.
- [ ] The printed one-pager with the two QR codes (preview and repository: `docs/ONE_PAGER.md`).
- [ ] The theme is the one you rehearsed: click the header's sun/moon switch once to pin it, or
      leave it alone to follow the laptop's colour scheme. The tablet keeps its own choice.
- [ ] Recording started on the laptop and on the tablet.
- [ ] The 90-second fallback recording exists (you record it yourself; it is not in git).
- [ ] `git status` is clean and the `docs/screenshots/` pictures open, in case the screen share fails.

## Numbers to say out loud

| Number | Value | Source |
|---|---|---|
| Products in the catalog | 64 | the `products` count in the reset response, measured 2026-12-11 |
| Ports | web 5173, Api 5080, MockErp 5090 | `./dev.sh` |
| Cold start of `./dev.sh` | 13.5 s to the three URLs (build outputs warm) | measured 2026-12-11 |
| Reset | 426 ms from the script; the console prints its own "Reset in N ms." | measured 2026-12-11 |
| Replay of the reorder task | 7 tool calls in about 5 s | measured 2026-12-11 |
| Test counts | 1034 .NET tests, 328 Vitest, 67 full-mode Playwright flows, 47 preview flows | measured 2026-12-18 at the need-by and quote outcomes gate (`CHANGELOG.md`); the `v1.0-demo` tag held 995, 196, 41 and 22 |
