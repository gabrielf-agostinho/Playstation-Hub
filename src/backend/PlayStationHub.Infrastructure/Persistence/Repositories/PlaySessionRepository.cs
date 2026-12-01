using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class PlaySessionRepository(HubDbContext dbContext) : IPlaySessionRepository
{
    public void Add(PlaySession session) => dbContext.PlaySessions.Add(session);

    public Task<PlaySession?> FindOpenForConsoleAsync(Guid consoleId, CancellationToken cancellationToken) =>
        dbContext.PlaySessions
            .Where(s => s.ConsoleId == consoleId && s.EndedAt == null && (s.Source == PlaySource.Console || s.Source == PlaySource.RemotePlay))
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<PlaySession> Items, int Total)> ListForGameAsync(Guid gameId, string? titleId, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.PlaySessions.AsNoTracking().Where(s => s.GameId == gameId || (titleId != null && s.TitleId == titleId));
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(s => s.EndedAt ?? s.LastSeenAt ?? s.StartedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return (items, total);
    }
}
