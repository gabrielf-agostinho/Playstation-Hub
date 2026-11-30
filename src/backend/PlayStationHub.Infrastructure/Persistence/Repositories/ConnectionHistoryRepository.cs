using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.History;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class ConnectionHistoryRepository(HubDbContext dbContext) : IConnectionHistoryRepository
{
    public void Add(ConnectionEvent entry) => dbContext.ConnectionEvents.Add(entry);

    public async Task<(IReadOnlyList<ConnectionEvent> Items, int Total)> QueryAsync(ConnectionHistoryFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var query = dbContext.ConnectionEvents.AsNoTracking();
        if (filter.ConsoleId is { } consoleId)
        {
            query = query.Where(e => e.ConsoleId == consoleId);
        }

        if (filter.From is { } from)
        {
            query = query.Where(e => e.OccurredAt >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(e => e.OccurredAt <= to);
        }

        if (filter.Kinds.Count > 0)
        {
            var kinds = filter.Kinds.ToList();
            query = query.Where(e => kinds.Contains(e.Kind));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.Id)
            .Skip(filter.Skip)
            .Take(filter.Take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return (items, total);
    }

    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        dbContext.ConnectionEvents.Where(e => e.OccurredAt < cutoff).ExecuteDeleteAsync(cancellationToken);
}
