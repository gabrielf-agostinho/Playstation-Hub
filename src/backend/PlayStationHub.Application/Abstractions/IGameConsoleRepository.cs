using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.Abstractions;

public interface IGameConsoleRepository
{
    Task<IReadOnlyList<GameConsole>> ListAsync(CancellationToken cancellationToken);

    Task<GameConsole?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> IpAddressInUseAsync(string ipAddress, Guid? exceptId, CancellationToken cancellationToken);

    Task<bool> HostIdInUseAsync(string hostId, Guid? exceptId, CancellationToken cancellationToken);

    void Add(GameConsole console);

    void Remove(GameConsole console);
}
