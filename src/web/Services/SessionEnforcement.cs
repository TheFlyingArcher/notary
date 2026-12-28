using Auth0.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Net.Http.Headers;
using Notary.Configuration;
using Notary.Session;

namespace Notary.Web.Services;

/// <summary>
/// Registration and request handling for ending idle sessions on the server
/// </summary>
public static class SessionEnforcement
{
    public static IServiceCollection AddSessionEnforcement(this IServiceCollection services, NotarySessionConfiguration settings)
    {
        services.AddSingleton(settings);
        services.AddSingleton<SessionPolicy>();
        services.AddSingleton<SessionActivityRegistry>();
        services.AddSingleton<SessionCookieEvents>();

        // Post-configured so that it wraps the handlers the Auth0 SDK configures
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .PostConfigure<SessionCookieEvents>((options, events) => events.Attach(options));

        return services;
    }

    /// <summary>
    /// When a page is loaded with a refused sign-in, end the Auth0 session too and go to the home page; otherwise
    /// "Log In" would sign the user straight back in. Other requests carry on as anonymous. Must follow
    /// UseAuthentication and precede UseAuthorization.
    /// </summary>
    public static IApplicationBuilder UseRejectedSessionLogout(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (!SessionCookieEvents.WasRejected(context) || !IsPageLoad(context.Request))
            {
                await next(context);
                return;
            }

            var properties = new LogoutAuthenticationPropertiesBuilder()
                .WithRedirectUri("/")
                .Build();

            await context.SignOutAsync(Auth0Constants.AuthenticationScheme, properties);
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        });

    private static bool IsPageLoad(HttpRequest request) =>
        HttpMethods.IsGet(request.Method)
        && request.GetTypedHeaders().Accept.Any(accept => accept.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase));
}
