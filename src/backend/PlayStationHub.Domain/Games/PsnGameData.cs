namespace PlayStationHub.Domain.Games;

/// <summary>A played title as the PSN reports it.</summary>
public sealed record PsnGameData(
    string TitleId,
    string Name,
    GamePlatform Platform,
    TimeSpan? PlayTime,
    int? PlayCount,
    DateTimeOffset? FirstPlayedAt,
    DateTimeOffset? LastPlayedAt);
