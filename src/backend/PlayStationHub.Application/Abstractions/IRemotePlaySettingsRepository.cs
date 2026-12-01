using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Application.Abstractions;

public interface IRemotePlaySettingsRepository
{
    Task<RemotePlaySettings?> FindAsync(CancellationToken cancellationToken);

    void Add(RemotePlaySettings settings);
}
