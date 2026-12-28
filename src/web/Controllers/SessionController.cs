using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Notary.Session;

namespace Notary.Web.Controllers;

/// <summary>
/// Where the browser reports that the user is still active
/// </summary>
[Route("api/session")]
public class SessionController(SessionActivityRegistry registry, TimeProvider timeProvider) : ControllerBase
{
    // Another site cannot send a custom header without a CORS preflight, which this application never allows
    private const string ActivityHeader = "X-Notary-Activity";

    [HttpPost("activity")]
    public async Task<IActionResult> Activity()
    {
        if (Request.Headers[ActivityHeader] != "1")
        {
            return BadRequest();
        }

        // Checked here rather than with [Authorize], which would redirect to Auth0 instead of answering 401
        var result = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var sessionId = result.Succeeded ? NotarySessionClaims.GetSessionId(result.Principal) : null;
        if (sessionId == null)
        {
            return Unauthorized();
        }

        var properties = result.Properties!;
        NotarySessionClaims.SetLastActivity(properties.Items, timeProvider.GetUtcNow());

        // Cleared so that the cookie handler dates the renewed cookie from now
        properties.IssuedUtc = null;
        properties.ExpiresUtc = null;

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal!, properties);
        registry.Touch(sessionId, NotarySessionClaims.GetTokenLifetime(result.Principal));

        return NoContent();
    }
}
