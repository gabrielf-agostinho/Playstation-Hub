using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.Abstractions;

/// <summary>Evidence from probing one address. Every field is null when the corresponding signal did not answer.</summary>
/// <param name="AnsweredPing">Null when ping was skipped (the console already answered) or is not permitted.</param>
public sealed record ProbeResult(
    ConsolePowerState? PowerState,
    string? HostId,
    bool? AnsweredPing,
    string? RunningAppName = null,
    string? RunningAppTitleId = null);

public interface IConsoleProbe
{
    Task<ProbeResult> ProbeAsync(string ipAddress, CancellationToken cancellationToken);
}
