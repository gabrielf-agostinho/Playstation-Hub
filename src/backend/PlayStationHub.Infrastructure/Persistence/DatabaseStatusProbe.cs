using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Infrastructure.Persistence;

internal sealed class DatabaseStatusProbe(HubDbContext dbContext) : IDatabaseStatusProbe
{
    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) =>
        dbContext.Database.CanConnectAsync(cancellationToken);
}
