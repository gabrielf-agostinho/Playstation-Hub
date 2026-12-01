using PlayStationHub.Domain.Games;

namespace PlayStationHub.Application.Abstractions;

public enum GameSort
{
    Title = 0,
    RecentlyAdded = 1,
}

/// <param name="SearchName">Already normalized with <see cref="Game.Searchable"/>.</param>
public sealed record GameFilter(string? SearchName, GamePlatform? Platform, string? Category, GameSort Sort, int Skip, int Take);

public interface IGameRepository
{
    Task<(IReadOnlyList<Game> Items, int Total)> QueryAsync(GameFilter filter, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken cancellationToken);

    Task<Game?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> TitleIdInUseAsync(string titleId, Guid? exceptId, CancellationToken cancellationToken);

    void Add(Game game);

    void Remove(Game game);
}
