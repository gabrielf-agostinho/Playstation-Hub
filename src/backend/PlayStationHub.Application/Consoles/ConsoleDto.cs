using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.Pairing;

namespace PlayStationHub.Application.Consoles;

public sealed record ConsoleDto(
    Guid Id,
    string Name,
    string IpAddress,
    string? MacAddress,
    string? HostId,
    ConsoleStatusDto Status,
    ConsolePairingDto? Pairing,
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
        console.Pairing is { } pairing ? new ConsolePairingDto(pairing.Source, pairing.PairedAt) : null,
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
    DateTimeOffset? ExpiresAt,
    string? RunningAppName,
    string? LastActivityName,
    DateTimeOffset? LastActivityAt)
{
    public static ConsoleStatusDto From(GameConsole console, DateTimeOffset now, TimeSpan freshnessWindow) => new(
        console.StateAt(now, freshnessWindow),
        console.LastKnownState,
        console.Reachability,
        console.IdentityMismatch,
        console.LastCheckedAt,
        console.LastSeenAt,
        console.StateChangedAt,
        console.LastCheckedAt + freshnessWindow,
        console.RunningAppName,
        console.LastActivityName,
        console.LastActivityAt);
}

/// <summary>Only whether and how the console is paired; the keys never leave the backend.</summary>
public sealed record ConsolePairingDto(PairingSource Source, DateTimeOffset PairedAt);

public sealed record SaveConsoleCommand(string Name, string IpAddress, string? MacAddress, string? HostId);
