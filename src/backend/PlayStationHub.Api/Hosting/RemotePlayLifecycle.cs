using PlayStationHub.Application.RemotePlay;

namespace PlayStationHub.Api.Hosting;

/// <summary>Cleans up after a crashed run at startup and ends the running session when the hub stops.</summary>
internal sealed class RemotePlayLifecycle(RemotePlaySessionManager sessions) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => sessions.RecoverAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => sessions.ShutdownAsync(cancellationToken);
}
