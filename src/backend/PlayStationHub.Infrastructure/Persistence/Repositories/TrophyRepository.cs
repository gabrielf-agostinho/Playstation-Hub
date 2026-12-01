using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Trophies;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class TrophyRepository(HubDbContext dbContext) : ITrophyRepository
{
    public Task<TrophyTitle?> FindByCommunicationIdAsync(string npCommunicationId, CancellationToken cancellationToken) =>
        dbContext.TrophyTitles.Include(t => t.Trophies).SingleOrDefaultAsync(t => t.NpCommunicationId == npCommunicationId, cancellationToken);

    public Task<TrophyTitle?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.TrophyTitles.AsNoTracking().Include(t => t.Trophies).SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public void Add(TrophyTitle title) => dbContext.TrophyTitles.Add(title);

    public async Task<(IReadOnlyList<TrophyTitle> Items, int Total)> QueryTitlesAsync(string? searchText, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.TrophyTitles.AsNoTracking();
        if (searchText is { } search)
        {
            query = query.Where(t => EF.Functions.Like(t.Name, $"%{search}%"));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(t => t.LastUpdatedAt).Skip(skip).Take(take).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (items, total);
    }

    public async Task<(IReadOnlyList<EarnedTrophyRow> Items, int Total)> QueryEarnedAsync(int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Trophies.AsNoTracking().Where(t => t.Earned);
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await query
            .OrderByDescending(t => t.EarnedAt)
            .Skip(skip)
            .Take(take)
            .Join(dbContext.TrophyTitles.AsNoTracking(), t => t.TrophyTitleId, title => title.Id, (t, title) => new { Trophy = t, Title = title })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ([.. rows.Select(r => new EarnedTrophyRow(r.Trophy, r.Title))], total);
    }

    public Task<Trophy?> FindTrophyAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Trophies.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<(int Bronze, int Silver, int Gold, int Platinum, int Titles, int Completed, double AverageProgress)> StatisticsAsync(CancellationToken cancellationToken)
    {
        // Counts come from each title's summary, which is complete even while trophy details are still being synchronized.
        var counts = await dbContext.TrophyTitles
            .Select(t => new { t.EarnedTrophies.Bronze, t.EarnedTrophies.Silver, t.EarnedTrophies.Gold, t.EarnedTrophies.Platinum })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var titles = counts.Count;
        var completed = await dbContext.TrophyTitles.CountAsync(t => t.Progress == 100, cancellationToken).ConfigureAwait(false);
        var average = titles == 0 ? 0 : await dbContext.TrophyTitles.AverageAsync(t => (double)t.Progress, cancellationToken).ConfigureAwait(false);
        return (
            counts.Sum(c => c.Bronze),
            counts.Sum(c => c.Silver),
            counts.Sum(c => c.Gold),
            counts.Sum(c => c.Platinum),
            titles,
            completed,
            average);
    }
}
