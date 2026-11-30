using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using PlayStationHub.Api.Hosting;
using PlayStationHub.Application.Security;
using PlayStationHub.Infrastructure.Paths;

namespace PlayStationHub.Api.Security;

internal static class SecuritySetup
{
    public const string LoginRateLimitPolicy = "login";

    public static IServiceCollection AddHubSecurity(this IServiceCollection services, HubPaths paths)
    {
        services.AddDataProtection()
            .SetApplicationName("PlayStationHub")
            .PersistKeysToFileSystem(new DirectoryInfo(paths.DataProtectionKeys));
        services.AddSingleton<PlayStationHub.Application.Abstractions.ISecretProtector, DataProtectionSecretProtector>();

        services.AddAuthentication(HubClaims.AuthenticationScheme)
            .AddCookie(HubClaims.AuthenticationScheme, options =>
            {
                options.Cookie.Name = HubClaims.CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.SlidingExpiration = true;
                options.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = context => WriteStatus(context, StatusCodes.Status401Unauthorized),
                    OnRedirectToAccessDenied = context => WriteStatus(context, StatusCodes.Status403Forbidden),
                    OnValidatePrincipal = ValidateSessionAsync,
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });

        return services;
    }

    /// <summary>
    /// Revalidates every session: password sessions die when the password changes, desktop sessions die
    /// with the process that issued them and are never honoured from another machine.
    /// </summary>
    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        var method = context.Principal?.FindFirst(HubClaims.SessionMethod)?.Value;
        var stamp = context.Principal?.FindFirst(HubClaims.SessionStamp)?.Value;
        var services = context.HttpContext.RequestServices;

        var valid = method switch
        {
            SessionMethods.Desktop => services.GetService<DesktopSession>() is { } desktop
                && desktop.InstanceId == stamp
                && LocalRequest.IsTrusted(context.HttpContext),
            SessionMethods.Password => stamp is not null
                && stamp == await services.GetRequiredService<AdministratorAccountService>()
                    .GetSecurityStampAsync(context.HttpContext.RequestAborted).ConfigureAwait(false),
            _ => false,
        };

        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(HubClaims.AuthenticationScheme).ConfigureAwait(false);
        }
    }

    private static Task WriteStatus(RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        context.Response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
