using Microsoft.AspNetCore.Authentication;
using PlayStationHub.Api.Hosting;
using PlayStationHub.Api.Security;
using PlayStationHub.Application.Security;

namespace PlayStationHub.Api.Endpoints;

internal static class AuthEndpoints
{
    public sealed record SessionResponse(bool Authenticated, string? Method, bool SetupRequired, bool SetupAllowed, bool DesktopMode);

    public sealed record PasswordRequest(string? Password);

    public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth").WithTags("Auth");

        group.MapGet("/session", GetSessionAsync).AllowAnonymous();
        group.MapPost("/setup", SetupAsync).AllowAnonymous().RequireRateLimiting(SecuritySetup.LoginRateLimitPolicy);
        group.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(SecuritySetup.LoginRateLimitPolicy);
        group.MapPost("/logout", (Delegate)LogoutAsync).AllowAnonymous();
        group.MapPost("/password", ChangePasswordAsync);
        group.MapGet("/desktop", DesktopSignInAsync).AllowAnonymous().ExcludeFromDescription();
    }

    private static async Task<SessionResponse> GetSessionAsync(
        HttpContext context,
        AdministratorAccountService accounts,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var configured = await accounts.IsConfiguredAsync(cancellationToken).ConfigureAwait(false);
        var authenticated = context.User.Identity?.IsAuthenticated == true;
        return new SessionResponse(
            authenticated,
            authenticated ? context.User.FindFirst(HubClaims.SessionMethod)?.Value : null,
            SetupRequired: !configured,
            SetupAllowed: !configured && LocalRequest.IsTrusted(context),
            DesktopMode: services.GetService<DesktopSession>() is not null);
    }

    private static async Task<IResult> SetupAsync(
        PasswordRequest request,
        HttpContext context,
        AdministratorAccountService accounts,
        CancellationToken cancellationToken)
    {
        if (!LocalRequest.IsTrusted(context))
        {
            return Results.Problem(
                "A senha de administrador só pode ser definida a partir do próprio computador onde o hub está instalado.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var stamp = await accounts.ConfigureAsync(request.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);

        // A desktop session keeps its desktop identity; other local sessions become password sessions.
        if (context.User.FindFirst(HubClaims.SessionMethod)?.Value != SessionMethods.Desktop)
        {
            await SessionSignIn.SignInAsync(context, SessionMethods.Password, stamp).ConfigureAwait(false);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> LoginAsync(
        PasswordRequest request,
        HttpContext context,
        AdministratorAccountService accounts,
        ILogger<PasswordRequest> logger,
        CancellationToken cancellationToken)
    {
        var stamp = await accounts.VerifyPasswordAsync(request.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);
        if (stamp is null)
        {
            logger.LogWarning("Failed sign-in attempt from {RemoteAddress}", context.Connection.RemoteIpAddress);
            return Results.Problem("Senha incorreta.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await SessionSignIn.SignInAsync(context, SessionMethods.Password, stamp).ConfigureAwait(false);
        logger.LogInformation("Administrator signed in from {RemoteAddress}", context.Connection.RemoteIpAddress);
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAsync(HttpContext context)
    {
        await context.SignOutAsync(HubClaims.AuthenticationScheme).ConfigureAwait(false);
        return Results.NoContent();
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        HttpContext context,
        AdministratorAccountService accounts,
        CancellationToken cancellationToken)
    {
        var stamp = await accounts.ChangePasswordAsync(
            request.CurrentPassword ?? string.Empty,
            request.NewPassword ?? string.Empty,
            cancellationToken).ConfigureAwait(false);

        if (context.User.FindFirst(HubClaims.SessionMethod)?.Value == SessionMethods.Password)
        {
            await SessionSignIn.SignInAsync(context, SessionMethods.Password, stamp).ConfigureAwait(false);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> DesktopSignInAsync(string? token, HttpContext context, IServiceProvider services)
    {
        var desktop = services.GetService<DesktopSession>();
        if (desktop is null || !LocalRequest.IsTrusted(context) || !desktop.IsValidToken(token))
        {
            return Results.Problem("Sessão de desktop inválida.", statusCode: StatusCodes.Status403Forbidden);
        }

        await SessionSignIn.SignInAsync(context, SessionMethods.Desktop, desktop.InstanceId).ConfigureAwait(false);
        return Results.Redirect("/");
    }
}
