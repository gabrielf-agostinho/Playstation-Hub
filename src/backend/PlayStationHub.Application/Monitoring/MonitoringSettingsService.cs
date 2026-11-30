using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.Application.Monitoring;

public sealed class MonitoringSettingsService(
    IMonitoringSettingsRepository repository,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<MonitoringSettingsService> logger)
{
    /// <summary>The stored settings, or the defaults when they were never saved.</summary>
    public async Task<MonitoringSettings> GetCurrentAsync(CancellationToken cancellationToken) =>
        await repository.FindAsync(cancellationToken).ConfigureAwait(false) ?? MonitoringSettings.CreateDefault(timeProvider.GetUtcNow());

    public async Task<MonitoringSettingsDto> GetAsync(CancellationToken cancellationToken) =>
        MonitoringSettingsDto.From(await GetCurrentAsync(cancellationToken).ConfigureAwait(false));

    public async Task<MonitoringSettingsDto> UpdateAsync(UpdateMonitoringSettingsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = timeProvider.GetUtcNow();
        var settings = await repository.FindAsync(cancellationToken).ConfigureAwait(false);
        if (settings is null)
        {
            settings = MonitoringSettings.CreateDefault(now);
            repository.Add(settings);
        }

        settings.Update(command.Enabled, command.IntervalSeconds, command.HistoryRetentionDays ?? settings.HistoryRetentionDays, now);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var dto = MonitoringSettingsDto.From(settings);
        logger.LogInformation("Console monitoring {State} every {IntervalSeconds}s", settings.Enabled ? "enabled" : "disabled", settings.IntervalSeconds);
        await eventPublisher.MonitoringSettingsChangedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }
}
