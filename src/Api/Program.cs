using System.Text.Json.Serialization;
using DealerQuoteToOrder.Api;
using DealerQuoteToOrder.Api.Carts;
using DealerQuoteToOrder.Api.Catalog;
using DealerQuoteToOrder.Api.Data;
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
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseSqlite(database.ConnectionString)
    // A unique-index conflict is handled where it happens (cache upserts, idempotent submits);
    // the exception handler still logs anything that escapes.
    .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed)));
builder.Services.AddSingleton(PricingOptions.From(builder.Configuration));
builder.Services.AddErpClient(erp);
builder.Services.AddSingleton(OutboxOptions.From(builder.Configuration));
builder.Services.AddSingleton(DemoMode.From(builder.Configuration));
builder.Services.AddSingleton<OutboxControl>();
builder.Services.AddSingleton<IOutboxControl>(services => services.GetRequiredService<OutboxControl>());
builder.Services.AddHostedService<OutboxDispatcherService>();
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

await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedIfEmptyAsync(CancellationToken.None);
}

StartupBanner.Print(Console.Out, adminToken, database, erp);
await app.RunAsync();
