using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.Consoles;

public sealed record ConsoleDto(
    Guid Id,
    string Name,
    string IpAddress,
    string? MacAddress,
    string? HostId,
    ConsoleStatusDto Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static ConsoleDto From(GameConsole console, DateTimeOffset now, TimeSpan freshnessWindow) => new(
        console.Id,
        console.Name,
        console.IpAddress,
        console.MacAddress,
        console.HostId,
        ConsoleStatusDto.From(console, now, freshnessWindow),
        console.CreatedAt,
        console.UpdatedAt);
}

/// <param name="State">The state to display now; <see cref="ConsoleState.Stale"/> once <paramref name="ExpiresAt"/> has passed.</param>
/// <param name="LastKnownState">What the last check established, shown alongside a stale state.</param>
/// <param name="ExpiresAt">When the current evidence stops being trusted; null if never checked.</param>
public sealed record ConsoleStatusDto(
    ConsoleState State,
    ConsoleState LastKnownState,
    NetworkReachability Reachability,
    bool IdentityMismatch,
    DateTimeOffset? LastCheckedAt,
    DateTimeOffset? LastSeenAt,
    DateTimeOffset? StateChangedAt,
    DateTimeOffset? ExpiresAt)
{
    public static ConsoleStatusDto From(GameConsole console, DateTimeOffset now, TimeSpan freshnessWindow) => new(
        console.StateAt(now, freshnessWindow),
        console.LastKnownState,
        console.Reachability,
        console.IdentityMismatch,
        console.LastCheckedAt,
        console.LastSeenAt,
        console.StateChangedAt,
        console.LastCheckedAt + freshnessWindow);
}

public sealed record SaveConsoleCommand(string Name, string IpAddress, string? MacAddress, string? HostId);
