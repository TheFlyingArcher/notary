using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Claims;

namespace Notary.Session;

/// <summary>
/// What is added to a sign-in so that idle sessions can be recognised: two claims, and the time of last activity kept
/// with the cookie ticket
/// </summary>
public static class NotarySessionClaims
{
    public const string SessionId = "notary:session_id";

    public const string TokenLifetimeSeconds = "notary:token_lifetime";

    private const string LastActivityKey = "notary.last_activity";

    /// <summary>
    /// Give a new sign-in a random session id and record how long its ID token was issued for
    /// </summary>
    public static void AddTo(ClaimsIdentity identity, DateTime issuedAt, DateTime expiresAt)
    {
        identity.AddClaim(new Claim(SessionId, Guid.NewGuid().ToString("N")));

        // An absent time is reported as DateTime.MinValue
        if (issuedAt > DateTime.MinValue && expiresAt > issuedAt)
        {
            var seconds = (long)(expiresAt - issuedAt).TotalSeconds;
            identity.AddClaim(new Claim(TokenLifetimeSeconds, seconds.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public static string GetSessionId(ClaimsPrincipal user) => user?.FindFirst(SessionId)?.Value;

    public static TimeSpan? GetTokenLifetime(ClaimsPrincipal user) =>
        long.TryParse(user?.FindFirst(TokenLifetimeSeconds)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;

    public static DateTimeOffset? GetLastActivity(IDictionary<string, string> ticketItems) =>
        ticketItems.TryGetValue(LastActivityKey, out var value)
        && DateTimeOffset.TryParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
            ? time
            : null;

    public static void SetLastActivity(IDictionary<string, string> ticketItems, DateTimeOffset time) =>
        ticketItems[LastActivityKey] = time.ToString("O", CultureInfo.InvariantCulture);
}
