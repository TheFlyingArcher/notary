using Auth0.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Notary.Session;

namespace Notary.Web.Controllers
{
    [Route("[controller]")]
    public class AuthenticateController : Controller
    {
        private readonly SessionActivityRegistry _sessions;

        public AuthenticateController(SessionActivityRegistry sessions)
        {
            _sessions = sessions;
        }

        [Route("Login"), HttpGet]
        public async Task Login(string returnUrl="/")
        {
            var authProperties = new LoginAuthenticationPropertiesBuilder()
                .WithRedirectUri(returnUrl)
                .Build();

            await HttpContext.ChallengeAsync(Auth0Constants.AuthenticationScheme, authProperties);
        }

        // Open to anonymous callers: a second tab logging out after the cookie has gone must still land on the home
        // page rather than be challenged to log in
        [Route("Logout"), HttpGet]
        public async Task Logout()
        {
            var authProperties = new LogoutAuthenticationPropertiesBuilder()
                .WithRedirectUri("/")
                .Build();

            // Other tabs still hold this session; stop them using it
            var sessionId = NotarySessionClaims.GetSessionId(User);
            if (sessionId != null)
            {
                _sessions.End(sessionId);
            }

            // Sign out of Auth0
            await HttpContext.SignOutAsync(Auth0Constants.AuthenticationScheme, authProperties);

            // Clear auth cookies
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
