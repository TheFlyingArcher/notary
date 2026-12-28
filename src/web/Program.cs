using System.Threading.RateLimiting;
using Auth0.AspNetCore.Authentication;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using log4net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor.Services;
using Notary.Configuration;
using Notary.Interface.Service;
using Notary.Loading;
using Notary.Security;
using Notary.Service;
using Notary.Web.Services;


var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());

// log4net has no configuration file, so without this every log call in the application is discarded.
// This sends everything to the console, where the host (Visual Studio, Docker, systemd) collects it.
log4net.Config.BasicConfigurator.Configure(LogManager.GetRepository(typeof(Program).Assembly));

var config = new NotaryConfiguration();
NotaryConfigurationBinder.Bind(config, key => builder.Configuration[key]);
config.Validate();
OpenIdTenantGuard.Validate(config.OpenId, builder.Environment.EnvironmentName);

builder.Host.ConfigureContainer<ContainerBuilder>(c =>
{
    c.RegisterInstance(config).SingleInstance();
    c.Register(r => LogManager.GetLogger(typeof(Program))).As<ILog>().SingleInstance();
    c.RegisterType<WebCrlBaseUrlProvider>().As<ICrlBaseUrlProvider>().InstancePerLifetimeScope();
    RegisterModules.Register(c);
    // After the modules, so it replaces their default of having no user
    c.RegisterType<WebNotaryUserContext>().As<INotaryUserContext>().InstancePerLifetimeScope();
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers();

// The CRL endpoint is anonymous; throttle it per client
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("crl", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1)
        }));
});

if (config.OpenId != null)
{
    builder.Services.AddAuth0WebAppAuthentication(o =>
    {
        o.Domain = config.OpenId.Domain;
        o.ClientId = config.OpenId.ClientId;
        o.ClientSecret = config.OpenId.ClientSecret;
        o.OpenIdConnectEvents = new OpenIdConnectEvents { OnTokenValidated = SessionCookieEvents.OnTokenValidated };
    });
}
// Ends sessions that have been idle too long, whether or not the browser ran its own timer
builder.Services.AddSessionEnforcement(config.Session);

builder.Services.AddHttpContextAccessor();
builder.Services.AddMudServices();
// One tracker per Blazor circuit counts the service calls in flight for the loading overlay
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton(LoadingTrackerOptions.Default);
builder.Services.AddScoped<LoadingTracker>();

// UAT aid: on a fast machine nothing ever loads slowly enough to show the overlay. In Development only, setting
// NOTARY_SIMULATED_LATENCY_MS (milliseconds) delays every tracked call; the "https (slow calls)" launch profile does so.
var simulatedLatencyMs = builder.Environment.IsDevelopment()
    && int.TryParse(builder.Configuration["NOTARY_SIMULATED_LATENCY_MS"], out var latency) && latency > 0
    ? latency
    : 0;
if (simulatedLatencyMs > 0)
{
    builder.Services.AddScoped<ILoadingTracker>(sp => new SimulatedLatencyLoadingTracker(
        sp.GetRequiredService<LoadingTracker>(), TimeSpan.FromMilliseconds(simulatedLatencyMs), sp.GetRequiredService<TimeProvider>()));
}
else
{
    builder.Services.AddScoped<ILoadingTracker>(sp => sp.GetRequiredService<LoadingTracker>());
}
// CHANGELOG.md is published beside the application
builder.Services.AddSingleton(new ChangelogProvider(Path.Combine(AppContext.BaseDirectory, "CHANGELOG.md")));
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();

var app = builder.Build();

// Bring any plaintext or older-format private keys up to the current encryption before serving requests.
// A key that cannot be migrated is logged and left as is; it will fail to load rather than be used unprotected.
using (var scope = app.Services.CreateScope())
{
    var keyService = scope.ServiceProvider.GetRequiredService<IAsymmetricKeyService>();
    await keyService.MigrateStoredKeysAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();

app.UseForwardedHeaders();

app.UseRateLimiter();

// A service denies a user it does not authorize; report that to an HTTP caller as 401
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (NotaryAuthorizationException ex) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = ex.StatusCode;
    }
});

app.UseAuthentication();

app.UseRejectedSessionLogout();

app.UseAuthorization();

app.MapControllers();
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

app.Run();
