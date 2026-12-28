using System;
using Notary.Configuration;

namespace Notary.Session;

/// <summary>
/// Decides when the server stops honouring a signed-in session that has gone quiet
/// </summary>
public sealed class SessionPolicy(NotarySessionConfiguration settings, TimeProvider timeProvider)
{
    /// <summary>
    /// Allowed on top of the idle period and countdown. The browser reports activity at intervals, so the server can
    /// be behind it; the browser is what enforces the exact time.
    /// </summary>
    public static readonly TimeSpan ReportingGrace = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The longest silence any configuration can allow
    /// </summary>
    public static readonly TimeSpan LongestAllowedSilence =
        TimeSpan.FromMinutes(NotarySessionConfiguration.MaximumIdleTimeoutMinutes)
        + TimeSpan.FromSeconds(NotarySessionConfiguration.MaximumIdlePromptSeconds)
        + ReportingGrace;

    /// <summary>
    /// Get how long a session may go without activity
    /// </summary>
    /// <param name="tokenLifetime">How long the ID token was issued for, or null when it is not known</param>
    public TimeSpan GetAllowedSilence(TimeSpan? tokenLifetime) =>
        settings.GetEffectiveIdleTimeout(tokenLifetime) + settings.IdlePromptDuration + ReportingGrace;

    /// <summary>
    /// Get whether a session last active at the given time has been quiet for too long
    /// </summary>
    public bool IsStale(DateTimeOffset lastActivity, TimeSpan? tokenLifetime) =>
        timeProvider.GetUtcNow() - lastActivity > GetAllowedSilence(tokenLifetime);
}
