namespace PlayStationHub.Domain.Consoles;

/// <summary>Raw evidence gathered by one connectivity check.</summary>
/// <param name="ReportedPowerState">Present only when the console answered the discovery protocol.</param>
/// <param name="ReportedHostId">The host-id the answering console reported, if any.</param>
/// <param name="AnsweredPing">Whether an ICMP echo was answered; null when ping was not attempted or not permitted.</param>
/// <param name="RunningAppName">Title the console reported as running, if any.</param>
public sealed record ConsoleCheck(
    DateTimeOffset CheckedAt,
    ConsolePowerState? ReportedPowerState,
    string? ReportedHostId,
    bool? AnsweredPing,
    string? RunningAppName = null,
    string? RunningAppTitleId = null);
