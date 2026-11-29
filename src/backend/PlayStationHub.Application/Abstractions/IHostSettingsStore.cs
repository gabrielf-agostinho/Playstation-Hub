using PlayStationHub.Application.Hosting;

namespace PlayStationHub.Application.Abstractions;

public interface IHostSettingsStore
{
    HostSettings Load();

    Task SaveAsync(HostSettings settings, CancellationToken cancellationToken);
}
