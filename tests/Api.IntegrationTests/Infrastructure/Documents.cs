using System.Text.Json;

namespace DealerQuoteToOrder.Api.IntegrationTests.Infrastructure;

/// <summary>Wire shape of <c>Health</c> in the storefront contract.</summary>
public sealed record HealthDocument(string Status, string Service, string Version, string Database, DateTimeOffset Time);

/// <summary>Wire shape of <c>Settings</c> in the storefront contract.</summary>
public sealed record SettingsDocument(
    bool RealTimePricing,
    bool RealTimeInventory,
    string StorefrontAccess,
    bool EnableWebMcpTools,
    string Brand,
    string DemoBadge);

/// <summary>Wire shape of <c>SessionOption</c> in the storefront contract.</summary>
public sealed record SessionOptionDocument(string Email, string DisplayName, string Role, string? CustomerId, string? CustomerName);

/// <summary>Wire shape of <c>Session.user</c> in the storefront contract.</summary>
public sealed record SessionUserDocument(string Email, string DisplayName, string Role);

/// <summary>Wire shape of the <c>customer</c> and <c>shipTo</c> references in <c>Session</c>.</summary>
public sealed record NamedReferenceDocument(string Id, string Name);

/// <summary>Wire shape of <c>Session</c> in the storefront contract.</summary>
public sealed record SessionDocument(SessionUserDocument User, NamedReferenceDocument? Customer, NamedReferenceDocument? ShipTo);

/// <summary>Wire shape of <c>ResetResult</c> in the storefront contract.</summary>
public sealed record ResetResultDocument(DateTimeOffset ResetAt, int DurationMs, Dictionary<string, int> Counts);

/// <summary>Wire shape of <c>Problem</c> in the storefront contract.</summary>
public sealed record ProblemDocument(
    string? Type,
    string Title,
    int Status,
    string? Detail,
    string? Instance,
    string TraceId,
    Dictionary<string, string[]>? Errors);

/// <summary>Wire shape of <c>TokenResponse</c> in the MockErp contract.</summary>
public sealed record TokenDocument(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("token_type")] string TokenType,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int ExpiresIn,
    string? Scope);

/// <summary>Wire shape of <c>OAuthError</c> in the MockErp contract.</summary>
public sealed record OAuthErrorDocument(
    string Error,
    [property: System.Text.Json.Serialization.JsonPropertyName("error_description")] string? ErrorDescription);

/// <summary>Serializer options matching the Api's camel-case JSON.</summary>
public static class Json
{
    /// <summary>Case-insensitive web defaults.</summary>
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
}
