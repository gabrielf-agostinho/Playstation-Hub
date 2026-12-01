using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class RemotePlaySettingsRepository(HubDbContext dbContext) : IRemotePlaySettingsRepository
{
    public Task<RemotePlaySettings?> FindAsync(CancellationToken cancellationToken) =>
        dbContext.RemotePlaySettings.SingleOrDefaultAsync(s => s.Id == RemotePlaySettings.SingletonId, cancellationToken);

    public void Add(RemotePlaySettings settings) => dbContext.RemotePlaySettings.Add(settings);
}

internal sealed class RemotePlaySessionRepository(HubDbContext dbContext) : IRemotePlaySessionRepository
{
    public void Add(RemotePlaySession session) => dbContext.RemotePlaySessions.Add(session);

    public Task<RemotePlaySession?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.RemotePlaySessions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RemotePlaySession>> ListOpenAsync(CancellationToken cancellationToken) =>
        await dbContext.RemotePlaySessions
            .Where(s => s.State == RemotePlaySessionState.Starting || s.State == RemotePlaySessionState.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<(IReadOnlyList<RemotePlaySession> Items, int Total)> QueryAsync(Guid? consoleId, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.RemotePlaySessions.AsNoTracking();
        if (consoleId is { } id)
        {
            query = query.Where(s => s.ConsoleId == id);
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(s => s.StartedAt).Skip(skip).Take(take).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (items, total);
    }
}
