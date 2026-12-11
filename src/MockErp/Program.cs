using DealerQuoteToOrder.MockErp;
using DealerQuoteToOrder.MockErp.Auth;
using DealerQuoteToOrder.MockErp.Http;
using DealerQuoteToOrder.MockErp.Landing;
using DealerQuoteToOrder.MockErp.Mi;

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
builder.Services.AddProblemDetails();

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();

app.MapLanding();
app.MapHealth();
app.MapOAuth();
app.MapExecute();

StartupBanner.Print(Console.Out, credentials);
await app.RunAsync();
