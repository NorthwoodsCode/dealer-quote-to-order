using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace DealerQuoteToOrder.Api.Security;

/// <summary>
/// In-memory demo sessions keyed by an unguessable id. Sessions live for twelve hours, do not
/// survive a restart, and are not part of the database, so a demo reset leaves everyone signed in.
/// </summary>
public sealed class SessionStore(TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);
    private readonly ConcurrentDictionary<string, DemoSession> sessions = new(StringComparer.Ordinal);

    /// <summary>Creates a session for a seeded user and returns its id.</summary>
    public DemoSession Create(string email)
    {
        DateTimeOffset now = clock.GetUtcNow();
        DemoSession session = new(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)), email, now, now + Lifetime);
        sessions[session.Id] = session;
        return session;
    }

    /// <summary>Looks a session up, dropping it when expired.</summary>
    public bool TryGet(string id, out DemoSession session)
    {
        if (sessions.TryGetValue(id, out DemoSession? found))
        {
            if (found.ExpiresAt > clock.GetUtcNow())
            {
                session = found;
                return true;
            }

            sessions.TryRemove(id, out _);
        }

        session = default!;
        return false;
    }

    /// <summary>Ends a session. Unknown ids are ignored.</summary>
    public void Remove(string id) => sessions.TryRemove(id, out _);
}
