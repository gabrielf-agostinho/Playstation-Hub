using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.Pairing;

namespace PlayStationHub.Application.Pairing;

public sealed record ChiakiHostDto(
    string? Nickname,
    string? MacAddress,
    bool IsPs5,
    bool HasKeys,
    bool CanWake,
    Guid? MatchedConsoleId,
    string? MatchedConsoleName);

/// <param name="Found">False when no Chiaki-ng configuration exists on the hub's computer.</param>
public sealed record ChiakiHostsDto(bool Found, string? Location, IReadOnlyList<ChiakiHostDto> Hosts);

/// <param name="Content">A Chiaki-ng configuration file sent by the client; when null, the hub's own is read.</param>
public sealed record ChiakiHostsQuery(string? Content);

public sealed record ImportChiakiPairingCommand(string MacAddress, string? Content);

/// <summary>Imports Remote Play registration keys created by Chiaki-ng (see docs/console-protocol.md).</summary>
public sealed class PairingService(
    IGameConsoleRepository consoles,
    IChiakiConfigSource chiaki,
    ISecretProtector protector,
    MonitoringSettingsService monitoringSettings,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<PairingService> logger)
{
    /// <summary>Real Chiaki-ng configurations are a few KB; anything far larger is not one.</summary>
    public const int MaxContentLength = 512 * 1024;

    public async Task<ChiakiHostsDto> ListChiakiHostsAsync(ChiakiHostsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var config = await ReadAsync(query.Content, cancellationToken).ConfigureAwait(false);
        if (config is null)
        {
            return new ChiakiHostsDto(false, null, []);
        }

        var registered = await consoles.ListAsync(cancellationToken).ConfigureAwait(false);
        return new ChiakiHostsDto(true, config.Location, [.. config.Hosts.Select(host =>
        {
            var match = registered.FirstOrDefault(c => Matches(c, host));
            return new ChiakiHostDto(
                host.Nickname,
                host.MacAddress,
                host.IsPs5,
                HasKeys(host),
                HasKeys(host) && RemotePlayKeys.WakeCredential(host.RegistKey) is not null,
                match?.Id,
                match?.Name);
        })]);
    }

    public async Task<ConsoleDto?> ImportFromChiakiAsync(Guid consoleId, ImportChiakiPairingCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var console = await consoles.FindAsync(consoleId, cancellationToken).ConfigureAwait(false);
        if (console is null)
        {
            return null;
        }

        var config = await ReadAsync(command.Content, cancellationToken).ConfigureAwait(false)
            ?? throw new RequestValidationException(nameof(command.Content), "Nenhuma configuração do Chiaki-ng foi encontrada neste computador. Envie o arquivo Chiaki.conf.");

        var mac = ConsoleIdentifiers.NormalizeMacAddress(command.MacAddress);
        var host = config.Hosts.FirstOrDefault(h => h.MacAddress == mac)
            ?? throw new RequestValidationException(nameof(command.MacAddress), "Este console não está registrado no Chiaki-ng informado.");

        if (!host.IsPs5)
        {
            throw new RequestValidationException(nameof(command.MacAddress), "O registro selecionado não é de um PS5.");
        }

        if (!HasKeys(host) || RemotePlayKeys.WakeCredential(host.RegistKey) is null)
        {
            throw new RequestValidationException(nameof(command.MacAddress), "O registro do Chiaki-ng está incompleto. Refaça o registro do console no Chiaki-ng.");
        }

        if ((console.HostId is not null || console.MacAddress is not null) && !Matches(console, host))
        {
            throw new RequestValidationException(nameof(command.MacAddress), "Este registro do Chiaki-ng pertence a outro console.");
        }

        var now = timeProvider.GetUtcNow();
        console.Pair(ConsolePairing.Create(PairingSource.ChiakiNg, protector.Protect(host.RegistKey), protector.Protect(host.RpKey), host.RpKeyType, now), now);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Console {ConsoleId} paired from Chiaki-ng", console.Id);
        return await PublishAsync(console, now, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ConsoleDto?> RemoveAsync(Guid consoleId, CancellationToken cancellationToken)
    {
        var console = await consoles.FindAsync(consoleId, cancellationToken).ConfigureAwait(false);
        if (console is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        console.Unpair(now);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Console {ConsoleId} pairing removed", console.Id);
        return await PublishAsync(console, now, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ChiakiConfig?> ReadAsync(string? content, CancellationToken cancellationToken)
    {
        try
        {
            if (content is null)
            {
                return await chiaki.ReadLocalAsync(cancellationToken).ConfigureAwait(false);
            }

            if (content.Length > MaxContentLength)
            {
                throw new RequestValidationException("Content", "O arquivo é grande demais para ser uma configuração do Chiaki-ng.");
            }

            return chiaki.Parse(content);
        }
        catch (ChiakiConfigFormatException exception)
        {
            throw new RequestValidationException("Content", exception.Message);
        }
    }

    private async Task<ConsoleDto> PublishAsync(GameConsole console, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var window = (await monitoringSettings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).FreshnessWindow;
        var dto = ConsoleDto.From(console, now, window);
        await eventPublisher.ConsoleUpdatedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }

    private static bool HasKeys(ChiakiRegisteredHost host) =>
        host.RegistKey is { Length: RemotePlayKeys.KeySize } && host.RpKey is { Length: RemotePlayKeys.KeySize };

    /// <summary>Chiaki-ng's MAC is the console's discovery host-id, so it can match either identifier.</summary>
    private static bool Matches(GameConsole console, ChiakiRegisteredHost host)
    {
        if (host.MacAddress is null)
        {
            return false;
        }

        var hex = host.MacAddress.Replace(":", string.Empty, StringComparison.Ordinal);
        return console.HostId == hex || console.MacAddress == host.MacAddress;
    }
}
