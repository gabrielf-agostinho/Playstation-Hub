using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Application.Games;

public sealed record GameDto(
    Guid Id,
    string Title,
    string? TitleId,
    GamePlatform Platform,
    string? Category,
    string? CoverImageId,
    GameSource Source,
    double? PsnPlayTimeSeconds,
    int? PsnPlayCount,
    DateTimeOffset? PsnFirstPlayedAt,
    DateTimeOffset? PsnSyncedAt,
    DateTimeOffset? LastPlayedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static GameDto From(Game game) => new(
        game.Id,
        game.Title,
        game.TitleId,
        game.Platform,
        game.Category,
        game.CoverImageId,
        game.Source,
        game.PsnPlayTime?.TotalSeconds,
        game.PsnPlayCount,
        game.PsnFirstPlayedAt,
        game.PsnSyncedAt,
        game.LastPlayedAt,
        game.CreatedAt,
        game.UpdatedAt);
}

public sealed record PlaySessionDto(
    Guid Id,
    PlaySource Source,
    string TitleName,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    double? DurationSeconds,
    bool IsOpen)
{
    public static PlaySessionDto From(PlaySession session) => new(
        session.Id,
        session.Source,
        session.TitleName,
        session.StartedAt,
        session.EndedAt ?? session.LastSeenAt,
        (session.Duration ?? (session.IsOpen ? session.LastSeenAt - session.StartedAt : null))?.TotalSeconds,
        session.IsOpen);
}

public sealed record PlaySessionPage(IReadOnlyList<PlaySessionDto> Items, int Page, int PageSize, int Total);

public sealed record AddPlaySessionCommand(DateTimeOffset StartedAt, int DurationMinutes);

public sealed record GamePage(IReadOnlyList<GameDto> Items, int Page, int PageSize, int Total, IReadOnlyList<string> Categories);

public sealed record GameQuery(string? Search, GamePlatform? Platform, string? Category, GameSort Sort = GameSort.Title, int Page = 1, int PageSize = 48);

public sealed record SaveGameCommand(string Title, string? TitleId, GamePlatform Platform, string? Category);

public sealed class GameService(
    IGameRepository games,
    IPlaySessionRepository sessions,
    IImageCache images,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<GameService> logger)
{
    public const int MaxPageSize = 100;

    public async Task<GamePage> ListAsync(GameQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Page < 1 || query.PageSize is < 1 or > MaxPageSize)
        {
            throw new RequestValidationException(nameof(query.PageSize), $"Use página 1 ou maior e tamanho entre 1 e {MaxPageSize}.");
        }

        var search = string.IsNullOrWhiteSpace(query.Search) ? null : Game.Searchable(query.Search);
        var category = string.IsNullOrWhiteSpace(query.Category) ? null : query.Category.Trim();
        var (items, total) = await games.QueryAsync(
            new GameFilter(search, query.Platform, category, query.Sort, (query.Page - 1) * query.PageSize, query.PageSize),
            cancellationToken).ConfigureAwait(false);
        var categories = await games.CategoriesAsync(cancellationToken).ConfigureAwait(false);
        return new GamePage([.. items.Select(GameDto.From)], query.Page, query.PageSize, total, categories);
    }

    public async Task<GameDto?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await games.FindAsync(id, cancellationToken).ConfigureAwait(false) is { } game ? GameDto.From(game) : null;

    public async Task<GameDto> AddAsync(SaveGameCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var game = Game.AddManual(command.Title, command.TitleId, command.Platform, command.Category, timeProvider.GetUtcNow());
        await EnsureUniqueAsync(game, null, cancellationToken).ConfigureAwait(false);
        games.Add(game);
        return await SaveAsync(game, "added", cancellationToken).ConfigureAwait(false);
    }

    public async Task<GameDto?> UpdateAsync(Guid id, SaveGameCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var game = await games.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return null;
        }

        game.Edit(command.Title, command.TitleId, command.Platform, command.Category, timeProvider.GetUtcNow());
        await EnsureUniqueAsync(game, game.Id, cancellationToken).ConfigureAwait(false);
        return await SaveAsync(game, "updated", cancellationToken).ConfigureAwait(false);
    }

    public async Task<GameDto?> SetCoverAsync(Guid id, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var game = await games.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return null;
        }

        var imageId = await images.StoreAsync(content, contentType, cancellationToken).ConfigureAwait(false);
        game.SetCover(imageId, timeProvider.GetUtcNow());
        return await SaveAsync(game, "cover changed", cancellationToken).ConfigureAwait(false);
    }

    public async Task<PlaySessionPage?> ListSessionsAsync(Guid id, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            throw new RequestValidationException("PageSize", $"Use página 1 ou maior e tamanho entre 1 e {MaxPageSize}.");
        }

        var game = await games.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return null;
        }

        var (items, total) = await sessions.ListForGameAsync(game.Id, game.TitleId, (page - 1) * pageSize, pageSize, cancellationToken).ConfigureAwait(false);
        return new PlaySessionPage([.. items.Select(PlaySessionDto.From)], page, pageSize, total);
    }

    public async Task<PlaySessionDto?> AddSessionAsync(Guid id, AddPlaySessionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var game = await games.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var session = PlaySession.Manual(game.Id, game.Title, command.StartedAt, TimeSpan.FromMinutes(command.DurationMinutes), now);
        sessions.Add(session);
        game.RecordPlayedAt(session.EndedAt);
        await SaveAsync(game, "play session added", cancellationToken).ConfigureAwait(false);
        return PlaySessionDto.From(session);
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var game = await games.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return false;
        }

        games.Remove(game);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Game {GameId} removed", id);
        await eventPublisher.GamesChangedAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<GameDto> SaveAsync(Game game, string what, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Game {GameId} {What}", game.Id, what);
        await eventPublisher.GamesChangedAsync(cancellationToken).ConfigureAwait(false);
        return GameDto.From(game);
    }

    private async Task EnsureUniqueAsync(Game game, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (game.TitleId is { } titleId && await games.TitleIdInUseAsync(titleId, exceptId, cancellationToken).ConfigureAwait(false))
        {
            throw new RequestValidationException(nameof(Game.TitleId), "Já existe um jogo com este identificador na biblioteca.");
        }
    }
}
