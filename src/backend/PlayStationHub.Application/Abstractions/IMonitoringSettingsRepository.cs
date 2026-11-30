using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.Application.Abstractions;

public interface IMonitoringSettingsRepository
{
    Task<MonitoringSettings?> FindAsync(CancellationToken cancellationToken);

    void Add(MonitoringSettings settings);
}
