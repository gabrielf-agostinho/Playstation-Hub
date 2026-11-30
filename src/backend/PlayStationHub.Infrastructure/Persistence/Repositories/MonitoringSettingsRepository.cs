using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class MonitoringSettingsRepository(HubDbContext dbContext) : IMonitoringSettingsRepository
{
    public Task<MonitoringSettings?> FindAsync(CancellationToken cancellationToken) =>
        dbContext.MonitoringSettings.SingleOrDefaultAsync(s => s.Id == MonitoringSettings.SingletonId, cancellationToken);

    public void Add(MonitoringSettings settings) => dbContext.MonitoringSettings.Add(settings);
}
