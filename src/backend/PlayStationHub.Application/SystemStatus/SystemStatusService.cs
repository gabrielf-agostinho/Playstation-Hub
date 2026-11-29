using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Application.SystemStatus;

public enum ComponentHealth
{
    Healthy = 0,
    Unavailable = 1,
}

public sealed record SystemStatusDto(
    string Version,
    HostMode Mode,
    string OperatingSystem,
    DateTimeOffset StartedAt,
    DateTimeOffset CheckedAt,
    ComponentHealth Database,
    IReadOnlyList<ModuleStatus> Modules);

public sealed class SystemStatusService(
    HostRuntimeInfo runtimeInfo,
    IDatabaseStatusProbe databaseProbe,
    TimeProvider timeProvider,
    ILogger<SystemStatusService> logger)
{
    public async Task<SystemStatusDto> GetAsync(CancellationToken cancellationToken)
    {
        var databaseHealthy = await databaseProbe.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        if (!databaseHealthy)
        {
            logger.LogWarning("Database connectivity check failed");
        }

        return new SystemStatusDto(
            runtimeInfo.Version,
            runtimeInfo.Mode,
            runtimeInfo.OperatingSystem,
            runtimeInfo.StartedAt,
            timeProvider.GetUtcNow(),
            databaseHealthy ? ComponentHealth.Healthy : ComponentHealth.Unavailable,
            ModuleCatalog.Modules);
    }
}
