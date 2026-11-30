using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.Application.Monitoring;

public sealed record MonitoringSettingsDto(
    bool Enabled,
    int IntervalSeconds,
    int MinimumIntervalSeconds,
    int MaximumIntervalSeconds,
    int FreshnessWindowSeconds,
    DateTimeOffset UpdatedAt)
{
    public static MonitoringSettingsDto From(MonitoringSettings settings) => new(
        settings.Enabled,
        settings.IntervalSeconds,
        MonitoringSettings.MinimumIntervalSeconds,
        MonitoringSettings.MaximumIntervalSeconds,
        (int)settings.FreshnessWindow.TotalSeconds,
        settings.UpdatedAt);
}

public sealed record UpdateMonitoringSettingsCommand(bool Enabled, int IntervalSeconds);
