using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Domain.Trophies;

public enum TrophyType
{
    Bronze = 0,
    Silver = 1,
    Gold = 2,
    Platinum = 3,
}

/// <summary>A game's trophy list on the PSN (identified by its NP communication id).</summary>
public sealed class TrophyTitle
{
    public const int NameMaxLength = 160;

    private readonly List<Trophy> _trophies = [];

    private TrophyTitle()
    {
        NpCommunicationId = string.Empty;
        NpServiceName = string.Empty;
        Name = string.Empty;
        Platform = string.Empty;
        DefinedTrophies = new TrophyCounts(0, 0, 0, 0);
        EarnedTrophies = new TrophyCounts(0, 0, 0, 0);
    }

    public Guid Id { get; private set; }

    public string NpCommunicationId { get; private set; }

    /// <summary>"trophy" (PS3/PS4/Vita) or "trophy2" (PS5); required by the trophy endpoints.</summary>
    public string NpServiceName { get; private set; }

    public string Name { get; private set; }

    public string Platform { get; private set; }

    public string? IconImageId { get; private set; }

    public int Progress { get; private set; }

    public TrophyCounts DefinedTrophies { get; private set; }

    public TrophyCounts EarnedTrophies { get; private set; }

    /// <summary>The PSN's last change of this list; the trophies are re-read only when it changes.</summary>
    public DateTimeOffset LastUpdatedAt { get; private set; }

    /// <summary>When the trophies themselves were last read (null: only the summary is known).</summary>
    public DateTimeOffset? TrophiesSyncedAt { get; private set; }

    public IReadOnlyList<Trophy> Trophies => _trophies;

    public static TrophyTitle Create(string npCommunicationId, string npServiceName, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        NpCommunicationId = Required(npCommunicationId, nameof(NpCommunicationId)),
        NpServiceName = Required(npServiceName, nameof(NpServiceName)),
    };

    public bool NeedsTrophies(DateTimeOffset lastUpdatedAt) => TrophiesSyncedAt is null || lastUpdatedAt != LastUpdatedAt;

    public void ApplySummary(string name, string platform, string? iconImageId, int progress, TrophyCounts defined, TrophyCounts earned, DateTimeOffset lastUpdatedAt)
    {
        var trimmed = Required(name, nameof(Name));
        Name = trimmed.Length > NameMaxLength ? trimmed[..NameMaxLength] : trimmed;
        Platform = platform ?? string.Empty;
        IconImageId = iconImageId ?? IconImageId;
        Progress = Math.Clamp(progress, 0, 100);
        DefinedTrophies = defined;
        EarnedTrophies = earned;
        LastUpdatedAt = lastUpdatedAt;
    }

    /// <summary>Applies the full trophy list. Returns the trophies that became earned since the previous read.</summary>
    public IReadOnlyList<Trophy> ApplyTrophies(IEnumerable<TrophyData> trophies, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trophies);
        var newlyEarned = new List<Trophy>();
        foreach (var data in trophies)
        {
            var trophy = _trophies.FirstOrDefault(t => t.TrophyId == data.TrophyId);
            if (trophy is null)
            {
                trophy = new Trophy(Id, data.TrophyId);
                _trophies.Add(trophy);
            }

            if (trophy.Apply(data))
            {
                newlyEarned.Add(trophy);
            }
        }

        TrophiesSyncedAt = now;
        return newlyEarned;
    }

    private static string Required(string value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new DomainValidationException(field, "Valor obrigatório ausente na resposta da PSN.") : value.Trim();
}

/// <summary>One trophy as the PSN describes it, merged from the definition and the user's progress.</summary>
public sealed record TrophyData(
    int TrophyId,
    string? GroupId,
    TrophyType Type,
    string Name,
    string? Detail,
    string? IconUrl,
    bool Hidden,
    bool Earned,
    DateTimeOffset? EarnedAt,
    double? EarnedRate);

public sealed class Trophy
{
    public const int TextMaxLength = 500;

    internal Trophy(Guid trophyTitleId, int trophyId)
    {
        Id = Guid.CreateVersion7();
        TrophyTitleId = trophyTitleId;
        TrophyId = trophyId;
        Name = string.Empty;
    }

    private Trophy()
    {
        Name = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid TrophyTitleId { get; private set; }

    public int TrophyId { get; private set; }

    public string? GroupId { get; private set; }

    public TrophyType Type { get; private set; }

    public string Name { get; private set; }

    public string? Detail { get; private set; }

    public string? IconUrl { get; private set; }

    public bool Hidden { get; private set; }

    public bool Earned { get; private set; }

    public DateTimeOffset? EarnedAt { get; private set; }

    /// <summary>Percentage of players who earned it (rarity), when the PSN reports it.</summary>
    public double? EarnedRate { get; private set; }

    /// <summary>Returns true when the trophy was not earned before and is now.</summary>
    internal bool Apply(TrophyData data)
    {
        var becameEarned = !Earned && data.Earned;
        GroupId = data.GroupId;
        Type = data.Type;
        Name = Clip(data.Name) ?? string.Empty;
        Detail = Clip(data.Detail);
        IconUrl = data.IconUrl;
        Hidden = data.Hidden;
        Earned = data.Earned;
        EarnedAt = data.EarnedAt;
        EarnedRate = data.EarnedRate;
        return becameEarned;
    }

    private static string? Clip(string? text) => text is { Length: > TextMaxLength } ? text[..TextMaxLength] : text;
}

public sealed record TrophyEarned(
    Guid TrophyTitleId,
    string GameName,
    string TrophyName,
    TrophyType Type,
    DateTimeOffset? EarnedAt,
    DateTimeOffset OccurredAt) : IDomainEvent;
