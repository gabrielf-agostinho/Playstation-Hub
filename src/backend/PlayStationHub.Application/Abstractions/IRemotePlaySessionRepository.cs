using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Application.Abstractions;

public interface IRemotePlaySessionRepository
{
    void Add(RemotePlaySession session);

    Task<RemotePlaySession?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<RemotePlaySession>> ListOpenAsync(CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<(IReadOnlyList<RemotePlaySession> Items, int Total)> QueryAsync(Guid? consoleId, int skip, int take, CancellationToken cancellationToken);
}
