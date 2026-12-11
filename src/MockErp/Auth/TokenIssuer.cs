using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace DealerQuoteToOrder.MockErp.Auth;

/// <summary>Issues opaque bearer tokens and remembers them until they expire.</summary>
public sealed class TokenIssuer(TimeProvider clock)
{
    /// <summary>Token lifetime in seconds, as reported in <c>expires_in</c>.</summary>
    public const int LifetimeSeconds = 3600;

    private readonly ConcurrentDictionary<string, IssuedToken> tokens = new(StringComparer.Ordinal);

    /// <summary>Issues a fresh token for the given grant and optional scope.</summary>
    public IssuedToken Issue(string grantType, string? scope)
    {
        DateTimeOffset now = clock.GetUtcNow();
        IssuedToken token = new(
            Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)),
            grantType,
            scope,
            now,
            now.AddSeconds(LifetimeSeconds));
        tokens[token.AccessToken] = token;
        return token;
    }

    /// <summary>Returns the token when it is known and unexpired.</summary>
    public bool TryValidate(string accessToken, out IssuedToken token)
    {
        if (tokens.TryGetValue(accessToken, out IssuedToken? found) && found.ExpiresAt > clock.GetUtcNow())
        {
            token = found;
            return true;
        }

        tokens.TryRemove(accessToken, out _);
        token = default!;
        return false;
    }

    /// <summary>Forgets every token, for the demo reset.</summary>
    public void Clear() => tokens.Clear();
}
