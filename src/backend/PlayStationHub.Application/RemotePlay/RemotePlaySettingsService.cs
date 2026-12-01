using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Application.RemotePlay;

public sealed record RemotePlaySettingsDto(string? CustomExecutablePath, RemotePlayWindowMode WindowMode, DateTimeOffset UpdatedAt)
{
    public static RemotePlaySettingsDto From(RemotePlaySettings settings) => new(settings.CustomExecutablePath, settings.WindowMode, settings.UpdatedAt);
}

public sealed record UpdateRemotePlaySettingsCommand(string? CustomExecutablePath, RemotePlayWindowMode WindowMode);

public sealed class RemotePlaySettingsService(
    IRemotePlaySettingsRepository repository,
    IChiakiInstallationDetector detector,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<RemotePlaySettingsService> logger)
{
    public async Task<RemotePlaySettings> GetCurrentAsync(CancellationToken cancellationToken) =>
        await repository.FindAsync(cancellationToken).ConfigureAwait(false) ?? RemotePlaySettings.CreateDefault(timeProvider.GetUtcNow());

    public async Task<RemotePlaySettingsDto> GetAsync(CancellationToken cancellationToken) =>
        RemotePlaySettingsDto.From(await GetCurrentAsync(cancellationToken).ConfigureAwait(false));

    public async Task<RemotePlaySettingsDto> UpdateAsync(UpdateRemotePlaySettingsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = timeProvider.GetUtcNow();
        var settings = await repository.FindAsync(cancellationToken).ConfigureAwait(false);
        if (settings is null)
        {
            settings = RemotePlaySettings.CreateDefault(now);
            repository.Add(settings);
        }

        settings.Update(command.CustomExecutablePath, command.WindowMode, now);
        if (settings.CustomExecutablePath is { } path && detector.ValidateCustomExecutable(path) is { } error)
        {
            throw new RequestValidationException(nameof(command.CustomExecutablePath), error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Remote Play settings updated (custom executable: {HasCustom})", settings.CustomExecutablePath is not null);

        var dto = RemotePlaySettingsDto.From(settings);
        await eventPublisher.RemotePlaySettingsChangedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }
}
