using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.Consoles;

public sealed class ConsoleService(
    IGameConsoleRepository repository,
    MonitoringSettingsService monitoringSettings,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<ConsoleService> logger)
{
    public async Task<IReadOnlyList<ConsoleDto>> ListAsync(CancellationToken cancellationToken)
    {
        var consoles = await repository.ListAsync(cancellationToken).ConfigureAwait(false);
        var window = await FreshnessWindowAsync(cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        return [.. consoles.Select(c => ConsoleDto.From(c, now, window))];
    }

    public async Task<ConsoleDto?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var console = await repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
        return console is null ? null : ConsoleDto.From(console, timeProvider.GetUtcNow(), await FreshnessWindowAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<ConsoleDto> RegisterAsync(SaveConsoleCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var console = GameConsole.Register(command.Name, command.IpAddress, command.MacAddress, command.HostId, timeProvider.GetUtcNow());
        await EnsureUniqueAsync(console, exceptId: null, cancellationToken).ConfigureAwait(false);

        repository.Add(console);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var dto = ConsoleDto.From(console, timeProvider.GetUtcNow(), await FreshnessWindowAsync(cancellationToken).ConfigureAwait(false));
        logger.LogInformation("Console {ConsoleId} registered at {IpAddress}", console.Id, console.IpAddress);
        await eventPublisher.ConsoleAddedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }

    public async Task<ConsoleDto?> UpdateAsync(Guid id, SaveConsoleCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var console = await repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (console is null)
        {
            return null;
        }

        console.Update(command.Name, command.IpAddress, command.MacAddress, command.HostId, timeProvider.GetUtcNow());
        await EnsureUniqueAsync(console, console.Id, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var dto = ConsoleDto.From(console, timeProvider.GetUtcNow(), await FreshnessWindowAsync(cancellationToken).ConfigureAwait(false));
        logger.LogInformation("Console {ConsoleId} updated", console.Id);
        await eventPublisher.ConsoleUpdatedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        var console = await repository.FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (console is null)
        {
            return false;
        }

        repository.Remove(console);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Console {ConsoleId} removed", id);
        await eventPublisher.ConsoleRemovedAsync(id, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<TimeSpan> FreshnessWindowAsync(CancellationToken cancellationToken) =>
        (await monitoringSettings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).FreshnessWindow;

    private async Task EnsureUniqueAsync(GameConsole console, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await repository.IpAddressInUseAsync(console.IpAddress, exceptId, cancellationToken).ConfigureAwait(false))
        {
            throw new RequestValidationException(nameof(GameConsole.IpAddress), "Já existe um console cadastrado com este endereço IP.");
        }

        if (console.HostId is not null
            && await repository.HostIdInUseAsync(console.HostId, exceptId, cancellationToken).ConfigureAwait(false))
        {
            throw new RequestValidationException(nameof(GameConsole.HostId), "Já existe um console cadastrado com este identificador.");
        }
    }
}
