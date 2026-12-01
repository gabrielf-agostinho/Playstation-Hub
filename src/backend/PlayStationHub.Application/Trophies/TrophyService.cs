using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.Psn;
using PlayStationHub.Domain.Trophies;

namespace PlayStationHub.Application.Trophies;

public sealed record TrophyTitleDto(
    Guid Id,
    string Name,
    string Platform,
    string? IconImageId,
    int Progress,
    TrophyCounts Defined,
    TrophyCounts Earned,
    DateTimeOffset LastUpdatedAt,
    DateTimeOffset? TrophiesSyncedAt)
{
    public static TrophyTitleDto From(TrophyTitle title) => new(
        title.Id, title.Name, title.Platform, title.IconImageId, title.Progress, title.DefinedTrophies, title.EarnedTrophies, title.LastUpdatedAt, title.TrophiesSyncedAt);
}

/// <param name="Name">Null for a hidden trophy not yet earned, as on the console.</param>
public sealed record TrophyDto(
    Guid Id,
    TrophyType Type,
    string? Name,
    string? Detail,
    bool Hidden,
    bool Earned,
    DateTimeOffset? EarnedAt,
    double? EarnedRate,
    bool HasIcon)
{
    public static TrophyDto From(Trophy trophy)
    {
        var concealed = trophy.Hidden && !trophy.Earned;
        return new TrophyDto(
            trophy.Id,
            trophy.Type,
            concealed ? null : trophy.Name,
            concealed ? null : trophy.Detail,
            trophy.Hidden,
            trophy.Earned,
            trophy.EarnedAt,
            trophy.EarnedRate,
            !concealed && trophy.IconUrl is not null);
    }
}

public sealed record EarnedTrophyDto(TrophyDto Trophy, Guid TitleId, string TitleName);

public sealed record TrophyTitleDetailDto(TrophyTitleDto Title, IReadOnlyList<TrophyDto> Trophies);

public sealed record TrophySummaryDto(
    int? Level,
    int? LevelProgress,
    int? Tier,
    TrophyCounts Earned,
    int Titles,
    int CompletedTitles,
    double AverageProgress,
    DateTimeOffset? LastSyncAt,
    IReadOnlyList<EarnedTrophyDto> Recent);

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);

public sealed class TrophyService(ITrophyRepository trophies, IPsnAccountRepository accounts, IImageCache images)
{
    public const int MaxPageSize = 100;

    public async Task<TrophySummaryDto> SummaryAsync(CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false);
        var stats = await trophies.StatisticsAsync(cancellationToken).ConfigureAwait(false);
        var (recent, _) = await trophies.QueryEarnedAsync(0, 8, cancellationToken).ConfigureAwait(false);
        return new TrophySummaryDto(
            account?.TrophyLevel,
            account?.TrophyProgress,
            account?.TrophyTier,
            new TrophyCounts(stats.Bronze, stats.Silver, stats.Gold, stats.Platinum),
            stats.Titles,
            stats.Completed,
            stats.AverageProgress,
            account?.LastTrophySyncAt,
            [.. recent.Select(Earned)]);
    }

    public async Task<Page<TrophyTitleDto>> TitlesAsync(string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        Validate(page, pageSize);
        var (items, total) = await trophies.QueryTitlesAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), (page - 1) * pageSize, pageSize, cancellationToken).ConfigureAwait(false);
        return new Page<TrophyTitleDto>([.. items.Select(TrophyTitleDto.From)], page, pageSize, total);
    }

    public async Task<TrophyTitleDetailDto?> TitleAsync(Guid id, CancellationToken cancellationToken)
    {
        var title = await trophies.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (title is null)
        {
            return null;
        }

        var ordered = title.Trophies
            .OrderByDescending(t => t.Earned)
            .ThenByDescending(t => t.EarnedAt)
            .ThenBy(t => t.TrophyId);
        return new TrophyTitleDetailDto(TrophyTitleDto.From(title), [.. ordered.Select(TrophyDto.From)]);
    }

    public async Task<Page<EarnedTrophyDto>> EarnedAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        Validate(page, pageSize);
        var (items, total) = await trophies.QueryEarnedAsync((page - 1) * pageSize, pageSize, cancellationToken).ConfigureAwait(false);
        return new Page<EarnedTrophyDto>([.. items.Select(Earned)], page, pageSize, total);
    }

    /// <summary>Caches a trophy icon on first use; hidden unearned trophies do not reveal theirs.</summary>
    public async Task<string?> IconAsync(Guid trophyId, CancellationToken cancellationToken)
    {
        var trophy = await trophies.FindTrophyAsync(trophyId, cancellationToken).ConfigureAwait(false);
        if (trophy is null || (trophy.Hidden && !trophy.Earned) || !Uri.TryCreate(trophy.IconUrl, UriKind.Absolute, out var url))
        {
            return null;
        }

        return await images.CacheAsync(url, cancellationToken).ConfigureAwait(false);
    }

    private static EarnedTrophyDto Earned(EarnedTrophyRow row) => new(TrophyDto.From(row.Trophy), row.Title.Id, row.Title.Name);

    private static void Validate(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            throw new RequestValidationException("PageSize", $"Use página 1 ou maior e tamanho entre 1 e {MaxPageSize}.");
        }
    }
}
