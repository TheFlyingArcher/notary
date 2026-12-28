using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Notary.Session;
using System.Security.Claims;

namespace Notary.Web.Services;

/// <summary>
/// Marks each sign-in with what is needed to recognise an idle session, and refuses a sign-in cookie that has been
/// idle too long or has been logged out
/// </summary>
public sealed class SessionCookieEvents(SessionActivityRegistry registry, TimeProvider timeProvider)
{
    private const string RejectedKey = "notary.session_rejected";

    /// <summary>
    /// Whether this request arrived with a sign-in that was refused
    /// </summary>
    public static bool WasRejected(HttpContext context) => context.Items.ContainsKey(RejectedKey);

    /// <summary>
    /// Runs when the identity provider's ID token has been accepted, before the cookie is written
    /// </summary>
    public static Task OnTokenValidated(TokenValidatedContext context)
    {
        if (context.Principal?.Identity is ClaimsIdentity identity)
        {
            NotarySessionClaims.AddTo(identity, context.SecurityToken.IssuedAt, context.SecurityToken.ValidTo);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Add these checks to the cookie, keeping whatever the Auth0 SDK has already set
    /// </summary>
    public void Attach(CookieAuthenticationOptions options)
    {
        var signingIn = options.Events.OnSigningIn;
        options.Events.OnSigningIn = async context =>
        {
            await signingIn(context);
            SigningIn(context);
        };

        var validatePrincipal = options.Events.OnValidatePrincipal;
        options.Events.OnValidatePrincipal = async context =>
        {
            await validatePrincipal(context);
            ValidatePrincipal(context);
        };
    }

    private void SigningIn(CookieSigningInContext context)
    {
        // Signing in again to renew the cookie already carries a time
        var sessionId = NotarySessionClaims.GetSessionId(context.Principal!);
        if (sessionId == null || NotarySessionClaims.GetLastActivity(context.Properties.Items) != null)
        {
            return;
        }

        NotarySessionClaims.SetLastActivity(context.Properties.Items, timeProvider.GetUtcNow());
        registry.Touch(sessionId, NotarySessionClaims.GetTokenLifetime(context.Principal!));
    }

    private void ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        // The SDK's handler may already have rejected it
        if (context.Principal?.Identity?.IsAuthenticated != true)
        {
            return;
        }

        // A cookie from before sessions were tracked has neither, and is refused
        var sessionId = NotarySessionClaims.GetSessionId(context.Principal);
        var lastActivity = NotarySessionClaims.GetLastActivity(context.Properties.Items);

        if (sessionId == null || lastActivity == null
            || !registry.Observe(sessionId, lastActivity.Value, NotarySessionClaims.GetTokenLifetime(context.Principal)))
        {
            context.RejectPrincipal();
            context.HttpContext.Items[RejectedKey] = true;
        }
    }
}
