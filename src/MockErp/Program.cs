using System.Text.Json.Serialization;
using DealerQuoteToOrder.MockErp;
using DealerQuoteToOrder.MockErp.Auth;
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
builder.Services.AddSingleton<ErpStore>();
builder.Services.AddSingleton<MockCatalog>();
builder.Services.AddMiProgram<Ois100Mi>();
builder.Services.AddMiProgram<MockPricingMi>();
builder.Services.AddMiProgram<MockInventoryMi>();

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();

app.MapLanding();
app.MapHealth();
app.MapOAuth();
app.MapExecute();
app.MapInspection();

StartupBanner.Print(Console.Out, credentials);
await app.RunAsync();
