using System.Text.Json.Serialization;
using DealerQuoteToOrder.MockErp;
using DealerQuoteToOrder.MockErp.Auth;
using DealerQuoteToOrder.MockErp.Chaos;
using DealerQuoteToOrder.MockErp.Events;
using DealerQuoteToOrder.MockErp.Http;
using DealerQuoteToOrder.MockErp.Landing;
using DealerQuoteToOrder.MockErp.Mi;
using DealerQuoteToOrder.MockErp.Orders;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "O";
});

MockErpCredentials credentials = MockErpCredentials.From(builder.Configuration);
builder.Services.AddSingleton(credentials);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TokenIssuer>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);
builder.Services.AddProblemDetails();
ErpEventsTarget eventsTarget = ErpEventsTarget.From(builder.Configuration);
builder.Services.AddSingleton(eventsTarget);
builder.Services.AddHttpClient(ErpEventsPoster.ClientName, client =>
{
    client.BaseAddress = eventsTarget.ApiUrl ?? new Uri("http://localhost/");
    client.Timeout = TimeSpan.FromSeconds(15);
    if (eventsTarget.Secret is not null)
    {
        client.DefaultRequestHeaders.Add(ErpEventsTarget.SecretHeader, eventsTarget.Secret);
    }
});
builder.Services.AddSingleton<ErpEventsPoster>();
builder.Services.AddSingleton<ErpStore>();
builder.Services.AddSingleton<ChaosState>();
builder.Services.AddSingleton<MockCatalog>();
builder.Services.AddMiProgram<Ois100Mi>();
builder.Services.AddMiProgram<MockPricingMi>();
builder.Services.AddMiProgram<MockInventoryMi>();

WebApplication app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ChaosMiddleware>();

app.MapLanding();
app.MapHealth();
app.MapOAuth();
app.MapExecute();
app.MapInspection();
app.MapShipEvents();
app.MapChaos();

StartupBanner.Print(Console.Out, credentials, eventsTarget);
await app.RunAsync();
