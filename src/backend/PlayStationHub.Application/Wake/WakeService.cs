using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.History;
using PlayStationHub.Domain.Pairing;

namespace PlayStationHub.Application.Wake;

public enum WakeOutcome
{
    Succeeded = 0,
    AlreadyOn = 1,
    TimedOut = 2,
    Failed = 3,
}

public sealed record WakeResultDto(WakeOutcome Outcome, string Message, double ElapsedSeconds, ConsoleDto Console);

public sealed class WakeInProgressException : Exception
{
    public WakeInProgressException()
        : base("Já existe um pedido para despertar este console em andamento.")
    {
    }

    public WakeInProgressException(string message)
        : base(message)
    {
    }

    public WakeInProgressException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Wakes a paired console from rest mode: repeats the wake-up request and checks the console until it
/// reports itself awake, as Chiaki-ng does, so the reported result is observed rather than assumed.
/// </summary>
public sealed class WakeService(
    IGameConsoleRepository consoles,
    ConsoleMonitorService monitor,
    MonitoringSettingsService monitoringSettings,
    IConsoleWaker waker,
    ISecretProtector protector,
    IConnectionHistoryRepository history,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<WakeService> logger)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(25);
    public static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(1);

    private static readonly ConcurrentDictionary<Guid, byte> InProgress = new();

    public async Task<WakeResultDto?> WakeAsync(Guid consoleId, CancellationToken cancellationToken)
    {
        var console = await consoles.FindAsync(consoleId, cancellationToken).ConfigureAwait(false);
        if (console is null)
        {
            return null;
        }

        if (console.Pairing is not { } pairing)
        {
            throw new RequestValidationException("Pairing", "Pareie o console antes de despertá-lo.");
        }

        var settings = await monitoringSettings.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        var started = timeProvider.GetUtcNow();
        if (console.StateAt(started, settings.FreshnessWindow) == ConsoleState.Online)
        {
            return new WakeResultDto(WakeOutcome.AlreadyOn, "O console já está ligado.", 0, ConsoleDto.From(console, started, settings.FreshnessWindow));
        }

        if (!InProgress.TryAdd(consoleId, 0))
        {
            throw new WakeInProgressException();
        }

        try
        {
            return await RunAsync(console, pairing, started, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            InProgress.TryRemove(consoleId, out _);
        }
    }

    private async Task<WakeResultDto> RunAsync(GameConsole console, ConsolePairing pairing, DateTimeOffset started, CancellationToken cancellationToken)
    {
        await RecordAsync(console, ConnectionEventKind.WakeRequested, null, cancellationToken).ConfigureAwait(false);

        ulong? credential;
        try
        {
            credential = RemotePlayKeys.WakeCredential(protector.Unprotect(pairing.ProtectedRegistKey));
        }
        catch (CryptographicException exception)
        {
            logger.LogWarning(exception, "Pairing keys of console {ConsoleId} cannot be decrypted", console.Id);
            credential = null;
        }

        if (credential is not { } value)
        {
            return await FailAsync(console, WakeOutcome.Failed, "As chaves de pareamento não podem ser lidas. Remova o pareamento e pareie novamente.", started, cancellationToken).ConfigureAwait(false);
        }

        logger.LogInformation("Waking console {ConsoleId} at {IpAddress}", console.Id, console.IpAddress);
        try
        {
            while (timeProvider.GetUtcNow() - started < Timeout)
            {
                await waker.SendWakeAsync(console.IpAddress, value, cancellationToken).ConfigureAwait(false);
                await Task.Delay(ResendInterval, timeProvider, cancellationToken).ConfigureAwait(false);

                var checkedConsole = await monitor.CheckAsync(console.Id, cancellationToken).ConfigureAwait(false);
                if (checkedConsole?.Status.LastKnownState == ConsoleState.Online && !checkedConsole.Status.IdentityMismatch)
                {
                    var elapsed = timeProvider.GetUtcNow() - started;
                    await RecordAsync(console, ConnectionEventKind.WakeSucceeded, $"Ligado em {elapsed.TotalSeconds:0} s.", cancellationToken).ConfigureAwait(false);
                    logger.LogInformation("Console {ConsoleId} woke up after {Seconds:0.0}s", console.Id, elapsed.TotalSeconds);
                    return new WakeResultDto(WakeOutcome.Succeeded, "O console foi despertado.", elapsed.TotalSeconds, checkedConsole);
                }
            }
        }
        catch (ConsoleNetworkException exception)
        {
            logger.LogWarning(exception, "Wake request for console {ConsoleId} could not be sent", console.Id);
            return await FailAsync(console, WakeOutcome.Failed, exception.Message, started, cancellationToken).ConfigureAwait(false);
        }

        return await FailAsync(
            console,
            WakeOutcome.TimedOut,
            $"O console não confirmou que ligou em {Timeout.TotalSeconds:0} segundos. Verifique se ele está em repouso com \"Permanecer conectado à internet\" ativado e se o pareamento é deste console.",
            started,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<WakeResultDto> FailAsync(GameConsole console, WakeOutcome outcome, string message, DateTimeOffset started, CancellationToken cancellationToken)
    {
        await RecordAsync(console, ConnectionEventKind.WakeFailed, message, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Wake of console {ConsoleId} ended as {Outcome}", console.Id, outcome);

        var now = timeProvider.GetUtcNow();
        var current = await consoles.FindAsync(console.Id, cancellationToken).ConfigureAwait(false) ?? console;
        var window = (await monitoringSettings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).FreshnessWindow;
        return new WakeResultDto(outcome, message, (now - started).TotalSeconds, ConsoleDto.From(current, now, window));
    }

    private async Task RecordAsync(GameConsole console, ConnectionEventKind kind, string? detail, CancellationToken cancellationToken)
    {
        history.Add(ConnectionEvent.ForWake(console, kind, detail, timeProvider.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
