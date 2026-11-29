using System.Reflection;
using PlayStationHub.Api.Hosting;
using PlayStationHub.Api.Realtime;
using PlayStationHub.Api.Security;
using PlayStationHub.Application.SystemStatus;

namespace PlayStationHub.Api.Endpoints;

internal static class SystemEndpoints
{
    public sealed record HealthResponse(string Status, string Version);

    public sealed record SystemStatusResponse(SystemStatusDto System, int ConnectedClients);

    public static void MapSystemEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/health", (HostRuntimeInfo runtime) => new HealthResponse("ok", runtime.Version))
            .AllowAnonymous()
            .WithTags("System");

        var group = routes.MapGroup("/api/system").WithTags("System");

        group.MapGet("/status", async (SystemStatusService service, ConnectionRegistry registry, CancellationToken cancellationToken) =>
            new SystemStatusResponse(await service.GetAsync(cancellationToken).ConfigureAwait(false), registry.Count));

        group.MapPost("/shutdown", RequestShutdown).AllowAnonymous().ExcludeFromDescription();
    }

    public static string GetVersion() =>
        typeof(SystemEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    /// <summary>Lets the desktop shell stop the backend gracefully before resorting to killing it.</summary>
    private static IResult RequestShutdown(HttpContext context, IServiceProvider services, IHostApplicationLifetime lifetime, ILogger<HealthResponse> logger)
    {
        var desktop = services.GetService<DesktopSession>();
        if (desktop is null
            || !LocalRequest.IsTrusted(context)
            || !desktop.IsValidToken(context.Request.Headers[DesktopSession.TokenHeader]))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        logger.LogInformation("Shutdown requested by the desktop shell");
        lifetime.StopApplication();
        return Results.Accepted();
    }
}
