using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Monitoring;

public sealed class MonitoringSettings
{
    public const int SingletonId = 1;
    public const int MinimumIntervalSeconds = 15;
    public const int MaximumIntervalSeconds = 3600;
    public const int DefaultIntervalSeconds = 30;
    public const int MinimumRetentionDays = 1;
    public const int MaximumRetentionDays = 365;
    public const int DefaultRetentionDays = 30;

    /// <summary>A check made on demand stays valid this long when periodic monitoring is off.</summary>
    private static readonly TimeSpan MinimumFreshness = TimeSpan.FromSeconds(60);

    private MonitoringSettings()
    {
    }

    public int Id { get; private set; }

    public bool Enabled { get; private set; }

    public int IntervalSeconds { get; private set; }

    /// <summary>Connection history older than this is deleted.</summary>
    public int HistoryRetentionDays { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public TimeSpan Interval => TimeSpan.FromSeconds(IntervalSeconds);

    /// <summary>How long a check is trusted: two missed periodic checks make the state stale.</summary>
    public TimeSpan FreshnessWindow
    {
        get
        {
            var twoIntervals = Interval * 2;
            return Enabled && twoIntervals > MinimumFreshness ? twoIntervals : MinimumFreshness;
        }
    }

    public static MonitoringSettings CreateDefault(DateTimeOffset now) => new()
    {
        Id = SingletonId,
        Enabled = true,
        IntervalSeconds = DefaultIntervalSeconds,
        HistoryRetentionDays = DefaultRetentionDays,
        UpdatedAt = now,
    };

    public void Update(bool enabled, int intervalSeconds, int historyRetentionDays, DateTimeOffset now)
    {
        if (historyRetentionDays is < MinimumRetentionDays or > MaximumRetentionDays)
        {
            throw new DomainValidationException(
                nameof(HistoryRetentionDays),
                $"A retenção do histórico deve estar entre {MinimumRetentionDays} e {MaximumRetentionDays} dias.");
        }

        if (intervalSeconds is < MinimumIntervalSeconds or > MaximumIntervalSeconds)
        {
            throw new DomainValidationException(
                nameof(IntervalSeconds),
                $"O intervalo deve estar entre {MinimumIntervalSeconds} segundos e {MaximumIntervalSeconds / 60} minutos.");
        }

        Enabled = enabled;
        IntervalSeconds = intervalSeconds;
        HistoryRetentionDays = historyRetentionDays;
        UpdatedAt = now;
    }
}
