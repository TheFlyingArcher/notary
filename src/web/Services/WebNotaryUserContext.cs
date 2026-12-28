using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Notary.Security;
using Notary.Session;

namespace Notary.Web.Services;

/// <summary>
/// The signed-in user of the current Blazor circuit or, outside a circuit, of the current HTTP request. A user whose
/// session has gone idle or been logged out is not reported, so services deny them even on a page that is still open.
/// </summary>
public sealed class WebNotaryUserContext(
    AuthenticationStateProvider authenticationStateProvider,
    IHttpContextAccessor httpContextAccessor,
    SessionActivityRegistry sessions) : INotaryUserContext
{
    public ClaimsPrincipal User
    {
        get
        {
            var user = SignedInUser;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return user!;
            }

            var sessionId = NotarySessionClaims.GetSessionId(user);
            return sessionId != null && sessions.IsActive(sessionId) ? user : null!;
        }
    }

    private ClaimsPrincipal? SignedInUser
    {
        get
        {
            try
            {
                // A circuit's state is already resolved, so there is nothing to wait for
                var state = authenticationStateProvider.GetAuthenticationStateAsync();
                if (state.IsCompletedSuccessfully)
                {
                    return state.Result.User;
                }
            }
            catch (InvalidOperationException)
            {
                // Outside a circuit the provider has no state
            }

            return httpContextAccessor.HttpContext?.User;
        }
    }
}
