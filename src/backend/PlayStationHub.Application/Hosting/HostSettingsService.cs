using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Application.Security;

namespace PlayStationHub.Application.Hosting;

public sealed class HostSettingsService(
    IHostSettingsStore store,
    ActiveHostSettings active,
    AdministratorAccountService administratorAccount,
    IHubEventPublisher eventPublisher,
    ILogger<HostSettingsService> logger)
{
    public HostSettingsDto Get() => HostSettingsDto.From(store.Load(), active.Settings);

    public async Task<HostSettingsDto> UpdateAsync(UpdateHostSettingsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var settings = HostSettings.Create(command.ListenAddress, command.Port, command.UseHttps);

        if (!settings.IsLoopbackOnly && !await administratorAccount.IsConfiguredAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new RequestValidationException(
                nameof(HostSettings.ListenAddress),
                "Defina uma senha de administrador antes de permitir acesso pela rede local.");
        }

        await store.SaveAsync(settings, cancellationToken).ConfigureAwait(false);
        logger.LogInformation(
            "Host settings saved: {ListenAddress}:{Port} (HTTPS: {UseHttps})",
            settings.ListenAddress,
            settings.Port,
            settings.UseHttps);

        var dto = HostSettingsDto.From(settings, active.Settings);
        await eventPublisher.HostSettingsChangedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }
}
