using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class GameConsoleRepository(HubDbContext dbContext) : IGameConsoleRepository
{
    public async Task<IReadOnlyList<GameConsole>> ListAsync(CancellationToken cancellationToken) =>
        await dbContext.Consoles.OrderBy(c => c.Name).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<GameConsole?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Consoles.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> IpAddressInUseAsync(string ipAddress, Guid? exceptId, CancellationToken cancellationToken) =>
        dbContext.Consoles.AnyAsync(c => c.IpAddress == ipAddress && c.Id != exceptId, cancellationToken);

    public Task<bool> HostIdInUseAsync(string hostId, Guid? exceptId, CancellationToken cancellationToken) =>
        dbContext.Consoles.AnyAsync(c => c.HostId == hostId && c.Id != exceptId, cancellationToken);

    public void Add(GameConsole console) => dbContext.Consoles.Add(console);

    public void Remove(GameConsole console) => dbContext.Consoles.Remove(console);
}
