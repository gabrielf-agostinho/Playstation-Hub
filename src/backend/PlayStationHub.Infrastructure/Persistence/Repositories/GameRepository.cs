using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class GameRepository(HubDbContext dbContext) : IGameRepository
{
    public async Task<(IReadOnlyList<Game> Items, int Total)> QueryAsync(GameFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var query = dbContext.Games.AsNoTracking();
        if (filter.SearchName is { } search)
        {
            query = query.Where(g => g.SearchName.Contains(search));
        }

        if (filter.Platform is { } platform)
        {
            query = query.Where(g => g.Platform == platform);
        }

        if (filter.Category is { } category)
        {
            query = query.Where(g => g.Category == category);
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var ordered = filter.Sort switch
        {
            GameSort.RecentlyAdded => query.OrderByDescending(g => g.CreatedAt).ThenBy(g => g.SearchName),
            // Never-played games go last.
            GameSort.RecentlyPlayed => query.OrderBy(g => g.LastPlayedAt == null).ThenByDescending(g => g.LastPlayedAt).ThenBy(g => g.SearchName),
            _ => query.OrderBy(g => g.SearchName).ThenBy(g => g.Id),
        };
        var items = await ordered.Skip(filter.Skip).Take(filter.Take).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (items, total);
    }

    public async Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken) =>
        await dbContext.Games.Where(g => g.Category != null).Select(g => g.Category!).Distinct().OrderBy(c => c)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<Game?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Games.SingleOrDefaultAsync(g => g.Id == id, cancellationToken);

    public Task<bool> TitleIdInUseAsync(string titleId, Guid? exceptId, CancellationToken cancellationToken) =>
        dbContext.Games.AnyAsync(g => g.TitleId == titleId && g.Id != exceptId, cancellationToken);

    public Task<Game?> FindByTitleIdAsync(string titleId, CancellationToken cancellationToken) =>
        dbContext.Games.SingleOrDefaultAsync(g => g.TitleId == titleId, cancellationToken);

    public async Task<IReadOnlyList<Game>> FindUnlinkedByNameAsync(string searchName, CancellationToken cancellationToken) =>
        await dbContext.Games.Where(g => g.TitleId == null && g.SearchName == searchName).Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Add(Game game) => dbContext.Games.Add(game);

    public void Remove(Game game) => dbContext.Games.Remove(game);
}
