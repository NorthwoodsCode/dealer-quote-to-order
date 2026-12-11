using System.Text.Json.Serialization;
using DealerQuoteToOrder.Api;
using DealerQuoteToOrder.Api.Agent;
using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Api.Edi;
using DealerQuoteToOrder.Api.Endpoints;
using DealerQuoteToOrder.Api.Erp;
using DealerQuoteToOrder.Api.Extensions;
using DealerQuoteToOrder.Api.Handlers;
using DealerQuoteToOrder.Api.Http;
using DealerQuoteToOrder.Api.Outbox;
using DealerQuoteToOrder.Api.Pricing;
using DealerQuoteToOrder.Api.Security;
using DealerQuoteToOrder.Domain.Handlers;
using DealerQuoteToOrder.Domain.Orders;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
bool certifying = EdiCertifyCommand.TryParse(args, out string? certifyPartner);
string? certifyDatabase = null;
string? certifyWorkFolder = null;
if (certifying)
{
    (Dictionary<string, string?> certifySettings, certifyDatabase, certifyWorkFolder) = EdiCertifyCommand.Settings(builder.Environment.ContentRootPath, builder.Configuration);
    builder.Configuration.AddInMemoryCollection(certifySettings);
}

bool replayingEvals = EvalsReplayCommand.TryParse(args, out string? evalTask);
string? evalsDatabase = null;
if (replayingEvals)
{
    (Dictionary<string, string?> evalSettings, evalsDatabase) = EvalsReplayCommand.Settings(builder.Environment.ContentRootPath, builder.Configuration);
    builder.Configuration.AddInMemoryCollection(evalSettings);
}

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "O";
});

DatabaseOptions database = DatabaseOptions.From(builder.Configuration, builder.Environment);
AdminToken adminToken = AdminToken.From(builder.Configuration);
ErpOptions erp = ErpOptions.From(builder.Configuration);

builder.Services.AddSingleton(database);
builder.Services.AddSingleton(adminToken);
builder.Services.AddSingleton<DealerTokens>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseSqlite(database.ConnectionString)
    // A unique-index conflict is handled where it happens (cache upserts, idempotent submits);
    // the exception handler still logs anything that escapes.
    .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed)));
builder.Services.AddSingleton(PricingOptions.From(builder.Configuration));
builder.Services.AddErpClient(erp);
OutboxOptions outbox = OutboxOptions.From(builder.Configuration);
EdiOptions edi = EdiOptions.From(builder.Configuration, builder.Environment.ContentRootPath);
ErpEventsOptions erpEvents = ErpEventsOptions.From(builder.Configuration);
builder.Services.AddSingleton(outbox);
builder.Services.AddSingleton(edi);
builder.Services.AddSingleton(erpEvents);
builder.Services.AddSingleton<PartnerDirectory>();
builder.Services.AddSingleton<FixtureCatalog>();
builder.Services.AddSingleton<EdiCertifier>();
builder.Services.AddScoped<EdiControlNumberService>();
builder.Services.AddScoped<SsccAllocator>();
builder.Services.AddScoped<EdiDocumentStore>();
builder.Services.AddScoped<EdiDocumentReader>();
builder.Services.AddScoped<IEdiInboundProcessor, EdiInboundProcessor>();
builder.Services.AddScoped<ErpEventHandler>();
builder.Services.AddScoped<VarianceReport>();
builder.Services.AddSingleton(DemoMode.From(builder.Configuration));
builder.Services.AddSingleton<OutboxControl>();
builder.Services.AddSingleton<IOutboxControl>(services => services.GetRequiredService<OutboxControl>());
if (outbox.Enabled)
{
    builder.Services.AddHostedService<OutboxDispatcherService>();
}

if (edi.WatchInbox)
{
    builder.Services.AddHostedService<EdiInboxWatcher>();
}

builder.Services.AddSingleton(AgentOptions.From(builder.Configuration));
builder.Services.AddSingleton(EvalTaskCatalog.From(builder.Configuration, builder.Environment.ContentRootPath));
builder.Services.AddSingleton<AgentRateLimiter>();
builder.Services.AddSingleton<AgentAuditWriter>();
builder.Services.AddSingleton<AgentReplayRunner>();
builder.Services.AddScoped<AgentCartEditor>();
builder.Services.AddScoped<AgentToolService>();
builder.Services.AddScoped<AgentToolInvoker>();
builder.Services.AddScoped<EvalRunner>();
builder.Services.AddScoped<DatabaseSeeder>();
builder.Services.AddScoped<ProductCatalog>();
builder.Services.AddScoped<PriceService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<CartRepository>();
builder.Services.AddScoped<CartPresenter>();
builder.Services.AddOrderPipeline();
builder.Services.AddTransient<IHandler<SubmitOrderParameter, SubmitOrderResult>, RequireJobNameForLakeside>();
builder.Services
    .AddAuthentication(DemoAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, DemoAuthenticationHandler>(DemoAuthenticationHandler.SchemeName, displayName: null, configureOptions: null);
builder.Services.AddAuthorizationBuilder().AddPolicy(Policies.Ops, policy => policy.RequireRole(RoleNames.Ops));
builder.Services.AddProblemDetails(ProblemDetailsConfiguration.Configure);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

WebApplication app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseAuthentication();
app.UseMiddleware<AntiForgeryMiddleware>();
app.UseAuthorization();

app.MapHealth();
app.MapSettings();
app.MapSessions();
app.MapCatalog();
app.MapPricing();
app.MapConfigurator();
app.MapCarts();
app.MapOrders();
app.MapOps();
app.MapAgent();
app.MapEdi();
app.MapInternal();

await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedIfEmptyAsync(CancellationToken.None);
}

if (certifying)
{
    int exitCode = await EdiCertifyCommand.RunAsync(app.Services, certifyPartner, Console.Out, CancellationToken.None);
    SqliteConnection.ClearAllPools();
    File.Delete(certifyDatabase!);
    Directory.Delete(certifyWorkFolder!, recursive: true);
    return exitCode;
}

if (replayingEvals)
{
    int exitCode = await EvalsReplayCommand.RunAsync(app.Services, evalTask, Console.Out, CancellationToken.None);
    SqliteConnection.ClearAllPools();
    foreach (string suffix in new[] { string.Empty, "-wal", "-shm" })
    {
        File.Delete(evalsDatabase + suffix);
    }

    return exitCode;
}

if (erpEvents.Secret is null)
{
    app.Logger.LogWarning("{Variable} is not set, so the ERP event route answers 401 and ship events cannot be applied", ErpEventsOptions.SecretVariable);
}

List<(string CustomerId, string Token)> dealerTokens;
await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    DealerTokens derivation = scope.ServiceProvider.GetRequiredService<DealerTokens>();
    List<string> customerIds = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Customers.AsNoTracking().OrderBy(customer => customer.Id).Select(customer => customer.Id).ToListAsync();
    dealerTokens = [.. customerIds.Select(customerId => (customerId, derivation.For(customerId)))];
}

StartupBanner.Print(Console.Out, adminToken, database, erp, edi, dealerTokens);
await app.RunAsync();
return 0;
