using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Notary.Session;

/// <summary>
/// When each signed-in session was last active, and which have been logged out. An open Blazor circuit cannot see a
/// renewed sign-in cookie, so this is what it is checked against. Held in memory, so it serves a single web instance.
/// </summary>
public sealed class SessionActivityRegistry(SessionPolicy policy, TimeProvider timeProvider)
{
    private static readonly TimeSpan PruneInterval = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, Entry> _sessions = new(StringComparer.Ordinal);
    private long _nextPruneTicks;

    /// <summary>
    /// The number of sessions being tracked
    /// </summary>
    public int Count => _sessions.Count;

    /// <summary>
    /// Record that the user of a session has just done something
    /// </summary>
    public void Touch(string sessionId, TimeSpan? tokenLifetime) =>
        Record(sessionId, timeProvider.GetUtcNow(), tokenLifetime);

    /// <summary>
    /// Take note of the activity time carried by a sign-in cookie, keeping whichever time is newer
    /// </summary>
    /// <returns>Whether the session may still be used</returns>
    public bool Observe(string sessionId, DateTimeOffset lastActivity, TimeSpan? tokenLifetime)
    {
        Record(sessionId, lastActivity, tokenLifetime);
        return IsActive(sessionId);
    }

    /// <summary>
    /// Get whether a session is known, has not been logged out and has not been quiet for too long
    /// </summary>
    public bool IsActive(string sessionId) =>
        _sessions.TryGetValue(sessionId, out var entry)
        && entry.EndedAt == null
        && !policy.IsStale(entry.LastActivity, entry.TokenLifetime);

    /// <summary>
    /// Log a session out, so that nothing still holding it can use it
    /// </summary>
    public void End(string sessionId)
    {
        var now = timeProvider.GetUtcNow();
        _sessions.AddOrUpdate(sessionId,
            _ => new Entry(now, null, now),
            (_, entry) => entry with { EndedAt = now });
    }

    private void Record(string sessionId, DateTimeOffset lastActivity, TimeSpan? tokenLifetime)
    {
        Prune();
        _sessions.AddOrUpdate(sessionId,
            _ => new Entry(lastActivity, tokenLifetime, null),
            (_, entry) => entry.EndedAt != null || entry.LastActivity >= lastActivity
                ? entry
                : entry with { LastActivity = lastActivity, TokenLifetime = tokenLifetime });
    }

    // An entry this old is stale under any configuration, so forgetting it changes no answer
    private void Prune()
    {
        var now = timeProvider.GetUtcNow();
        if (now.UtcTicks < Interlocked.Read(ref _nextPruneTicks))
        {
            return;
        }

        Interlocked.Exchange(ref _nextPruneTicks, (now + PruneInterval).UtcTicks);

        foreach (var session in _sessions)
        {
            if (now - (session.Value.EndedAt ?? session.Value.LastActivity) > SessionPolicy.LongestAllowedSilence)
            {
                // Removes the entry only if it has not changed since it was read
                _sessions.TryRemove(session);
            }
        }
    }

    private sealed record Entry(DateTimeOffset LastActivity, TimeSpan? TokenLifetime, DateTimeOffset? EndedAt);
}
