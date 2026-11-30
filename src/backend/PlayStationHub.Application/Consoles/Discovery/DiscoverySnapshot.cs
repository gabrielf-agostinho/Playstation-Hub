namespace PlayStationHub.Application.Consoles.Discovery;

public enum DiscoveryStatus
{
    Idle = 0,
    Running = 1,
    Completed = 2,
    Cancelled = 3,
    Failed = 4,
}

public sealed record DiscoverySnapshot(
    DiscoveryStatus Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int DurationSeconds,
    IReadOnlyList<DiscoveredConsole> Consoles,
    string? Error)
{
    public static DiscoverySnapshot Idle(int durationSeconds) => new(DiscoveryStatus.Idle, null, null, durationSeconds, [], null);
}
