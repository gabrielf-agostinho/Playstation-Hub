using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Preferences;

namespace PlayStationHub.Application.Preferences;

public sealed class PreferencesService(
    IUserPreferencesRepository repository,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<PreferencesService> logger)
{
    public async Task<PreferencesDto> GetAsync(CancellationToken cancellationToken)
    {
        var preferences = await repository.FindAsync(cancellationToken).ConfigureAwait(false);
        return PreferencesDto.From(preferences ?? UserPreferences.CreateDefault(timeProvider.GetUtcNow()));
    }

    public async Task<PreferencesDto> UpdateAsync(UpdatePreferencesCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = timeProvider.GetUtcNow();
        var preferences = await repository.FindAsync(cancellationToken).ConfigureAwait(false);
        if (preferences is null)
        {
            preferences = UserPreferences.CreateDefault(now);
            repository.Add(preferences);
        }

        preferences.Update(command.HubName, command.AccentColor, command.ReduceMotion, command.SidebarCollapsed, now);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var dto = PreferencesDto.From(preferences);
        logger.LogInformation("User preferences updated");
        await eventPublisher.PreferencesChangedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }
}
