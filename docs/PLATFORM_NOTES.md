# Platform notes

Results of the "verify before you build" checklist, recorded on 2026-12-10 before Milestone 0.
Each entry says what was found, where, and whether it contradicts the specification. Vendor names
appear here only as "modeled on public documentation of X; not affiliated with X".

**Lookup caveat.** The sandbox's DNS resolver could not resolve the hosts for checks 5 to 8. The
morning lookups for those four checks went through a DNS-over-HTTPS resolver; the operating rules
since forbid working around a network failure, so the four entries below are marked
*re-open in a browser* for Brandon to confirm. Nothing in M0 depends on them.

| # | Check | Result | Source |
|---|---|---|---|
| 1 | `ModelContextProtocol` NuGet | Current stable **2.4.1** (published 2026-12-04), 2.x implements the 2026-07-28 MCP revision. Server registration is `services.AddMcpServer().WithStdioServerTransport()`; tool registration happens on the same builder. Matches the spec. Re-confirmed 2026-12-11 for M4 from the package's own XML documentation (no network): a tool class is marked `[McpServerToolType]`, each tool is a method with `[McpServerTool(Name, Title, ReadOnly, Destructive, Idempotent, OpenWorld)]` and `[Description]`, registered with `WithTools<T>()`; `McpServer.Create(ITransport, options, …)` with `StreamServerTransport` hosts the same tools in process for tests; a client is `McpClient.CreateAsync(transport)` with `ListToolsAsync` and `CallToolAsync`; a tool error is a `CallToolResult` with `IsError`. | https://www.nuget.org/packages/ModelContextProtocol and https://github.com/modelcontextprotocol/csharp-sdk/releases |
| 2 | WebMCP | Entry point is `document.modelContext`; `navigator.modelContext` was removed in Chrome 152. Availability is an origin trial. Matches the spec; the storefront's WebMCP tools stay optional behind `enableWebMcpTools`. Re-read 2026-12-11 for M4: `document.modelContext.registerTool({ name, description, inputSchema, execute, annotations }, { signal })` returns a promise; `unregisterTool` was removed in Chrome 148 and a tool is unregistered by aborting the signal it was registered with; `provideContext` and `clearContext` were removed in Chrome 147; annotations are `readOnlyHint`, `untrustedContentHint` (Chrome 149+), `consequentialHint` (154+) and `debugging` (156+); `execute(input, { signal })` returns a JSON-serialisable value; `outputSchema` arrives in Chrome 159; `toolchange`, `toolactivated` and `toolcancel` fire on `document.modelContext`. Still an origin trial with no flag documented, so the storefront registers tools only when the object exists. | https://developer.chrome.com/docs/ai/webmcp/updates.md.txt and https://developer.chrome.com/docs/ai/webmcp/imperative-api.md.txt |
| 3 | `OIS100MI` transactions and fields | Transactions confirmed: `AddBatchHead`, `AddBatchLine`, `Confirm`, `GetBatchHead`, `GetHead`, `GetLine`, `LstBatchLine`, `LstCOLineInfo`. Field meanings: `CUOR` "Customers order number (20)", `OREF` "Our reference (30)", `YREF` "Reference at customer (30)", `NREF` "Reference number (20)". `GetBatchHead` returns the `ORST` and `ORSL` statuses plus `CUOR`, `OREF`, `YREF`. The `Confirm` page documents no error codes and no dedupe, which is why the outbox and the resumable dispatch exist. Modeled on public documentation of Infor M3; not affiliated with Infor. | https://developer.infor.com/ois100mi-739941/ois100mi-customer-order-interface |
| 4 | MI REST execute path and gateway token flow | Programs are called through the gateway at `/M3/m3api-rest/v2/execute/{program}/{transaction}` with `GET` and the inputs as query parameters (re-read 2026-12-10 for M1). The response envelope carries `results[]`, `wasTerminated`, `terminationReason`, `terminationErrorType`, `bulkJobId` and the counters `nrOfSuccessfullTransactions` (that spelling is the platform's; MockErp reproduces it), `nrOfFailedTransactions` and `nrOfNotProcessedTransactions`. The documented token flow for a backend-service application is the OAuth 2.0 password grant. Matches the spec; MockErp implements the password and client-credentials grants. Modeled on public documentation of Infor ION API; not affiliated with Infor. | https://developer.infor.com/tutorials/api-gateway/new-section-5 |
| 5 | Handler and pipeline extension model | Base class with an `Order` property and a `NextHandler` link, synchronous in the real platform. Matches the spec's §5.5 model (ours is async). *Re-open in a browser.* Modeled on public documentation of Optimizely Configured Commerce; not affiliated with Optimizely. | https://docs.developers.optimizely.com/configured-commerce/docs/overview-of-handlers and https://docs.developers.optimizely.com/configured-commerce/docs/working-with-handlers |
| 6 | Front-end handler model in Spire | Front-end handlers are chained the same way as back-end handlers. No contradiction. *Re-open in a browser.* | https://docs.developers.optimizely.com/configured-commerce/docs/working-with-front-end-handlers-in-spire |
| 7 | Real-time pricing endpoint names | `/api/v1/realtimepricing` confirmed. `/api/v1/realtimeinventory` was **not** found on the fetched page and stays unconfirmed; the contract keeps the name the spec gives and labels it as ours. Cache key composition is per product, unit of measure, quantity and customer context. *Re-open in a browser.* | https://docs.developers.optimizely.com/configured-commerce/docs/real-time-pricing |
| 8 | WebMCP storefront tools in the August 2026 release | `enableWebMcpTools` appears in the platform's public storefront settings response as an observed key; it is not in the developer docs. Cited as observed, not documented, which is how the spec words it. *Re-open in a browser.* | https://docs.optimizely.com/configured-commerce/release-notes/august-2026-release |
| 9 | .NET support status | .NET 10 is the current LTS; .NET 11 shipped 2026-11-10 as STS. SDK installed: 10.0.405 (Microsoft build, user-local). Node release schedule: v20 end of life 2026-04-30, v22 2027-04-30, **v24 2028-04-30** (pinned in `.nvmrc`), v26 2029-04-30. | https://dotnet.microsoft.com/platform/support/policy and https://github.com/nodejs/Release |
| 10 | .NET from JavaScript without Blazor | The `wasmbrowser` template with `[JSExport]` interop needs the `wasm-tools` workload (`wasm-experimental` optional), which distro-packaged SDKs do not ship (dotnet/core issue 10103); the Microsoft build in `~/.dotnet` is used for that reason. Learn page updated 2026-12-02: project uses `Sdk="Microsoft.NET.Sdk.WebAssembly"` with `AllowUnsafeBlocks`; templates package `Microsoft.NET.Runtime.WebAssembly.Templates.net10` 10.0.16 (the unsuffixed package stops at 8.0.34); publish output under `bin/Release/net10.0/publish`; set `WasmEnableHotReload=false` for bundler-compatible output. Workload install is deferred to M1P. | https://learn.microsoft.com/aspnet/core/client-side/dotnet-interop and https://github.com/dotnet/core/issues/10103 |
| 11 | GitHub Pages from Actions | Current versions on 2026-12-10: `actions/checkout@v7.0.1`, `actions/setup-dotnet@v6.1.0`, `actions/setup-node@v7.2.0`, `gitleaks/gitleaks-action@v3.0.0`, `actions/configure-pages@v6.0.0`, `actions/upload-pages-artifact@v5.0.0`, `actions/deploy-pages@v5.0.1`. The first four are used in `.github/workflows/ci.yml`; the Pages trio waits for M1P (the GitHub Docs examples still show one major behind on each). A Pages workflow needs `permissions: pages: write` and `id-token: write` and the `github-pages` environment. The Pages source must be set to "GitHub Actions" once, by hand; `gh api repos/<owner>/<repo>/pages` reports it as `build_type: workflow`. | https://docs.github.com/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages |

## WebAssembly build without the workload (M1P)

Probed on 2026-12-10 with SDK 10.0.405. A project with `Sdk="Microsoft.NET.Sdk.WebAssembly"` does
not need `dotnet workload install wasm-tools`: restore pulls the runtime pack from NuGet and
`dotnet publish` succeeds, logging "Publishing without optimizations" (no ahead-of-time
compilation, no native relinking). The publish folder is about 12 MB including the `.br` and `.gz`
twins of each file. This resolves the deferral in row 10 above; the workload is not installed.

## MI field lookups for M1 (2026-12-10)

Read from the public `OIS100MI` program pages before the MockErp contract v0.2.0 was written.
Modeled on public documentation of Infor M3; not affiliated with Infor.

| Transaction | Mandatory inputs | Optional inputs read |
|---|---|---|
| `AddBatchHead` | `CUNO` | `CONO`, `ORTP`, `RLDT`, `FACI`, `CUOR` (20), `MODL`, `TEDL`, `YREF` (30), `TEPY`, `ADID` (6), `CUCD`, `OREF` (30), `CUDT`, `ORDT`, `WHLO`, `NREF` (20) |
| `AddBatchLine` | `ORNO`, `ITNO` | `CONO`, `ORQT`, `WHLO`, `DWDT`, `SAPR`, `ALUN`, `ITDS`, `CUOR`, `SPUN`, `ADID`, `TEPY`, `MODL` |
| `Confirm` | `ORNO` | `CONO`, `CTYP`; the page documents no error codes |
| `GetBatchHead`, `GetHead`, `LstBatchLine` | `ORNO` | `CONO` |
| `GetLine` | `ORNO`, `PONR` | `CONO`, `POSX` |

What the pages do not say, and how the mock fills the gap:

- **Output fields are collapsed on the public pages.** The earlier read confirmed that
  `GetBatchHead` returns `ORST`, `ORSL`, `CUOR`, `OREF`, `YREF` and that `AddBatchLine` returns
  `PONR`. Everything else the mock returns is mock behaviour: the status values `05` (open batch),
  `22` (confirmed) and `66` (shipped), the `GetLine` record mirroring the `AddBatchLine` inputs,
  and the output `MockBatchOrno` on `Confirm` and `GetHead`.
- **`Mock`-prefixed names** (specification §5.2 asks for this list): programs `MockPricingMI` and
  `MockInventoryMI`; transactions `MockGetPrice` and `MockGetAvailability`; output fields
  `MockBatchOrno`, `MockListPrice`, `MockAvailableQty`, `MockConfirmedOrno` (on `GetBatchHead`); the
  transaction `MockLstBatchHeadByRef` (M2, lists batches by `CUOR`); and the mock-only routes `/_chaos`
  (GET and POST) and `/_reset`. `CUOR` on `AddBatchLine` is an input the public pages list and is used
  as the line reference the dispatcher matches on resume. The
  program index does list availability and price transactions ("Calculate ATP for given item",
  "Retrieve warehouse balance for given item", price updates), but their transaction names were not
  opened, so the prefix stays.
- **Error codes are ours.** `MISSING_FIELD`, `NOT_FOUND`, `ALREADY_CONFIRMED`, `EMPTY_BATCH`,
  `UNKNOWN_CUSTOMER` and `UNKNOWN_ITEM` travel in `results[].errorCode` with HTTP 200, with
  `errorMessage` and `errorField` beside them. The platform documents the envelope shape, not the
  codes.
- **Our references on the batch head:** the web order number goes in `CUOR` (customer's order
  number, 20 wide), the PO number in `YREF` (reference at customer, 30), the ship-to id in `ADID`
  (6). Fields are not invented: every name the mock accepts appears in the table above.
- **Index caveat.** The title "GetHead" appears four times on the program index with different
  slugs; only the unsuffixed slug was read. The others were not opened.

Source: https://developer.infor.com/ois100mi-739941/ois100mi-customer-order-interface and the
transaction pages linked from it.

## Toolchain facts found while building M0

- **xunit.v3 on the .NET 10 SDK requires Microsoft.Testing.Platform mode.** `dotnet test` prints
  "Testing with VSTest target is no longer supported" otherwise. The opt-in moved into
  `global.json` (`"test": { "runner": "Microsoft.Testing.Platform" }`); `dotnet.config` is not read
  by SDK 10.0.405. A test project with zero tests makes `dotnet test` exit 8, so every test project
  must hold at least one test. https://aka.ms/dotnet-test-mtp-error
- **`coverlet.collector` is VSTest-only** and cannot run under the new runner.
- **Shouldly expression-tree assertions** (`ShouldAllBe`, `ShouldContain` with a predicate) cannot
  contain `is` patterns; use `!= null`.
- **IDE0005 (unnecessary usings) needs `GenerateDocumentationFile`** on, so test projects keep XML
  doc generation enabled and suppress CS1591 instead of turning docs off.
- **create-vite 8** scaffolds non-interactively with
  `npm create vite@latest web -- --template react-ts --eslint --no-devtools --no-immediate --no-interactive`
  and ships TypeScript 6; `openapi-typescript` 7.13 still declares a TypeScript 5 peer (see
  `docs/DECISIONS.md`).
- **nvm in scripts:** `. "$NVM_DIR/nvm.sh" --no-use` then `nvm use --silent` from the folder
  holding `.nvmrc`; `nvm.sh` is not written for `set -u`, so the guard relaxes it around the call.

## Toolchain and browser facts found while building M1P

- **An exported `TOOLCHAIN_HELPERS_ONLY=1` leaks into child scripts.** `scripts/audit.sh` exported
  it to source the helpers without the guard, so the `./test.sh` it launched also skipped the guard
  and ran with the stale Node 20 symlink the audit puts first on PATH for gitleaks. Under that Node,
  Vitest's fork pool fails with "Cannot read properties of undefined (reading 'bind')" and reports
  "no tests". The audit now sets the variable without exporting it and unsets it after sourcing.
  Found on the first full audit run (2026-12-11); every earlier run had used `--no-tests`.
- **`nvm use` does not reorder PATH.** When the selected version's `bin` is already somewhere on
  PATH, nvm leaves it there, so a stale `node` earlier on PATH (the Node 20 symlink in
  `~/.local/bin` on this machine) still answers `node --version` and the guard stops with its
  "wrong Node major version" message. `scripts/lib/toolchain.sh` now prepends the directory of
  `nvm which <.nvmrc version>` after `nvm use`. (`nvm which current` is no use there: nvm reads
  "current" from whatever `node` answers, so it names the stale version and prints nothing.)
- **`Vary: Origin` defeats Cache Storage matches for Vite's assets.** `vite preview` answers every
  file with `Vary: Origin` (its CORS middleware). With `Vary` honoured, the `crossorigin` script and
  stylesheet requests that Vite writes into `index.html` did not match the entries
  `cache.addAll` had stored, while the navigation and favicon did, so the offline shell rendered
  blank. `cache.match(request, { ignoreVary: true })` fixes it. GitHub Pages sends
  `Vary: Accept-Encoding`, which Cache Storage does not see on either request.

## EDI lookups for M3 (2026-12-11)

The SSCC-18 gate asks the check digit to match published GS1 examples. GS1's own page "How to
calculate a check digit manually" (https://www.gs1.org/services/how-calculate-check-digit-manually)
answered HTTP 403 to the tool's fetch, so it was not read directly; per the operating rules the
refusal was not worked around. The examples below were taken from public copies and from vendor
documentation that reproduce the same method, and the GS1 page is listed for Brandon to confirm by
hand.

| Example | Source | Check digit |
|---|---|---|
| GTIN-13 body `629104150021` (the worked example of GS1's manual method: weights 3 and 1 from the right, check digit brings the sum to the next multiple of ten) | GS1's method as reproduced at https://www.ibm.com/support/pages/how-calculate-check-digit-manually; original at https://www.gs1.org/services/how-calculate-check-digit-manually | 3 |
| SSCC-18 body `10614141192837465` (extension digit 1, the GS1 US documentation prefix `0614141`) | Sample check digit computations in a warehouse-management product's documentation, https://docs.infor.com/wms/11.5.x/en-us/sceolh/cts1612894308275.html (modeled on public documentation of Infor; not affiliated with Infor) | 7 |
| SSCC-18 body `10614141123456789` | A labeling vendor's explainer, https://www.cleverence.com/label/blog/sscc-serial-numbers-never-reuse (not affiliated) | 7 |

`tests/Edi.Tests/Labels/Sscc18Tests.cs` pins all three plus the single-digit cases that fix the
weight pattern (`1` gives 7, `10` gives 9). The demo partner's company prefix `0999999` is
synthetic; `0614141` appears only in the two published examples above.

X12 004010 codes the writers use, from the standard's element dictionary as commonly published:
data element 717 (AK501 transaction set acknowledgment code `A`, `E`, `R`), 718 (AK502 transaction
set syntax error codes `1` to `5`), 715 (AK901 group acknowledgment code `A`, `E`, `R`, `P`), 716
(AK905 group syntax error codes `1` to `6`), 587 (BAK02 acknowledgment type `AD`, `AC`, `RJ`) and
668 (ACK01 line item status `IA`, `IP`, `IQ`, `IR`). The 856 uses the shipment, order, pack, item
hierarchy (BSN05 `0001`) with the SSCC in `MAN*GM`; the 810 totals in `TDS` are in cents.

## Study guide (M5)

One entry per pattern the POC borrows. "What the real platform does" repeats only what the lookups
above recorded, with the same sources; where no lookup covers a point, the entry says so instead of
guessing. File paths are the code on the `m5-polish` branch.

### Handler chain

**What the real platform does.** A handler is a class with a base class that exposes an `Order`
(its place in the chain) and a link to the next handler; it continues by calling the next one and
stops by returning. In the real platform this is synchronous, and front-end handlers are chained
the same way as back-end ones (rows 5 and 6). Modeled on public documentation of Optimizely
Configured Commerce; not affiliated with Optimizely.

**What the POC does.** `src/Domain/Handlers` holds `IHandler`, `HandlerBase` (with `Order`,
`NextHandler`, `NextAsync`) and `HandlerChainBuilder`. The Api registers the five submit handlers
as transient services (`src/Api/Handlers/HandlerRegistration.cs`) plus the Lakeside extension at
650 (`src/Api/Extensions/RequireJobNameForLakeside.cs`), and builds a fresh chain per submit in
`src/Api/Endpoints/OrderEndpoints.cs` and `src/Api/Edi/EdiInboundProcessor.cs`.

**The difference.** The methods are asynchronous and take a cancellation token, because the
handlers call the ERP. The POC has no front-end handler chain, and `HandlerChainBuilder` rejects duplicate
orders instead of choosing one. ADR-0003.

### Real-time pricing cache

**What the real platform does.** The endpoint is `/api/v1/realtimepricing` (confirmed); the cache
key is composed of product, unit of measure, quantity and customer context (row 7).
`/api/v1/realtimeinventory` was not found on the fetched page, so the POC's inventory route is
labelled as ours. Modeled on public documentation of Optimizely Configured Commerce; not
affiliated with Optimizely.

**What the POC does.** `POST /api/v1/realtimepricing` (`src/Api/Endpoints/PricingEndpoints.cs`)
calls `src/Api/Pricing/PriceService.cs`: a `PriceCache` row younger than 30 s is answered as
`cache`, else the ERP is asked (`live`) through the `erp-read` client with time budgets, retry and
a circuit breaker (`src/Api/Erp/ErpServiceCollectionExtensions.cs`), else the last row is
returned as `stale`. The key adds ship-to, warehouse and currency. `InventoryService` does the
same for availability.

**The difference.** The cache is a table in SQLite with one TTL, not a distributed cache with
platform-managed invalidation. The `source` and `asOf` fields and the stale-on-error rule are the
POC's own design (ADR-0004), not something the platform notes document.

### Integration jobs (outbox and dispatcher)

**What the real platform does.** The lookups in this file do not cover the platform's integration
job mechanism, so nothing is claimed about it here. The ERP side that the POC dispatches to is
documented in the MI rows below: the `Confirm` page lists no error codes and no deduplication
(row 3), which is why the dispatcher exists.

**What the POC does.** `EnqueueOutbox` writes an `Outbox` row in the order's transaction
(`src/Api/Handlers/EnqueueOutbox.cs`); `OutboxDispatcherService` drains due rows and
`OutboxDispatcher` delivers each in recorded steps (`src/Api/Outbox`); failures back off, and the
fifth failure dead-letters the order. Ops retry from the console. ADR-0002, ADR-0007.

**The difference.** One in-process worker, one row at a time, over SQLite. There is no job
scheduler, no job history table beyond the outbox and integration log, and no broker.

### MI-style API

**What the real platform does.** Programs are called through a gateway at
`/M3/m3api-rest/v2/execute/{program}/{transaction}` with `GET` and query parameters; the response
envelope carries `results[]`, `wasTerminated`, `terminationReason`, `terminationErrorType`,
`bulkJobId` and the success, failure and not-processed counters; the documented token flow for a
backend service is the OAuth 2.0 password grant (rows 3 and 4). Modeled on public documentation of
Infor M3 and Infor ION API; not affiliated with Infor.

**What the POC does.** `src/MockErp` serves `/oauth/token` (password and client-credentials
grants, `Auth/TokenEndpoint.cs`) and the execute route (`Mi/ExecuteEndpoint.cs`) for the
`OIS100MI` transactions and the `Mock`-prefixed programs (`Mi/Ois100Mi.cs`, `MockPricingMi.cs`,
`MockInventoryMi.cs`). `src/Api/Erp/MiErpClient.cs` is the only caller. Contract:
`contracts/mockerp.openapi.yaml`.

**The difference.** Error codes, status values (`05`, `22`, `66`) and every `Mock` name are ours;
the platform documents the envelope, not the codes. The mock keeps orders in process memory, answers
one currency, and adds chaos controls and ship events the platform does not
have.

### WebMCP tools

**What the real platform does.** The browser entry point is `document.modelContext`; a tool is
registered with `registerTool` and unregistered by aborting the signal it was registered with;
availability is an origin trial (row 2). The commerce platform lists `enableWebMcpTools` in its
public storefront settings response, observed and not documented (row 8). Modeled on public
documentation of Optimizely Configured Commerce; not affiliated with Optimizely. The browser API
is documented by Chrome.

**What the POC does.** `web/src/agent/webmcp.ts` registers three tools (`northwoods_cart_context`,
`northwoods_search_products`, `northwoods_set_cart_lines`) only when the object exists, the
operator's WebMCP flag and the kill switch are on, and a buyer is signed in; each `execute` calls
the storefront's own endpoints with the channel header `webmcp`.

**The difference.** The flag and the kill switch are POC settings (`Settings` table); the tools
are a subset of the seven in the tool layer and never submit. Nothing in the demo depends on a
browser that ships the API.

### X12 documents

**What the real platform does.** The platform notes do not cover the standard itself; the codes
the writers use come from the X12 004010 element dictionary as commonly published (the last
section above): acknowledgment codes in the 997 (data elements 717, 718, 715, 716), the 855
acknowledgment type (587) and line status (668), the 856 shipment, order, pack, item hierarchy
with the SSCC in `MAN*GM`, and the 810 totals.

**What the POC does.** `src/Edi` reads one 850 and writes the 997, 855, 856 and 810 for one
synthetic partner (`edi/partners/BIGBOX.json`), with golden files in `edi/fixtures/expected` and
SSCC-18 labels in `src/Edi/Labels/Sscc18.cs`. `src/Api/Edi` ties it to files, the database and
the handler chain. ADR-0006.

**The difference.** Only the segments those five documents use; no 999, no TA1, no segment
dictionary, no second partner beyond the test partners, no VAN or AS2.

### MCP server

**What the real platform does.** Not a platform feature. The C# SDK package documents a tool class
marked `[McpServerToolType]`, tool methods marked `[McpServerTool]` with `[Description]`,
registration with `WithTools<T>()` on `AddMcpServer().WithStdioServerTransport()`, and a tool error
as a `CallToolResult` with `IsError` (row 1).

**What the POC does.** `src/McpServer/Program.cs` hosts `StorefrontTools` over stdio with
`API_URL` and `DEALER_TOKEN` in its environment; each of the seven tools calls the Api's
`/api/v1/agent` route and turns a problem response into an error result.

**The difference.** The server holds no logic of its own: pricing, scoping, caps and audit are the
Api's. It is a local stdio process, not a hosted endpoint (`docs/AZURE_MAPPING.md`).
