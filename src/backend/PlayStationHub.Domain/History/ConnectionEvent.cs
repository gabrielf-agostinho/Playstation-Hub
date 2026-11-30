using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Domain.History;

public enum ConnectionEventKind
{
    /// <summary>A connectivity check ran; recorded even when nothing changed.</summary>
    Check = 0,

    /// <summary>The state or network reachability of the console changed.</summary>
    StateChanged = 1,
}

/// <summary>One entry of a console's connection history.</summary>
public sealed class ConnectionEvent
{
    public const int DetailMaxLength = 200;

    private ConnectionEvent()
    {
    }

    public long Id { get; private set; }

    public Guid ConsoleId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public ConnectionEventKind Kind { get; private set; }

    public ConsoleState State { get; private set; }

    public ConsoleState? PreviousState { get; private set; }

    public NetworkReachability Reachability { get; private set; }

    public string? Detail { get; private set; }

    public static ConnectionEvent ForCheck(GameConsole console, DateTimeOffset at) => new()
    {
        ConsoleId = console.Id,
        OccurredAt = at,
        Kind = ConnectionEventKind.Check,
        State = console.LastKnownState,
        Reachability = console.Reachability,
        Detail = console.IdentityMismatch ? "Outro console respondeu neste endereço." : null,
    };

    public static ConnectionEvent ForStateChange(GameConsole console, ConsoleState previousState, DateTimeOffset at) => new()
    {
        ConsoleId = console.Id,
        OccurredAt = at,
        Kind = ConnectionEventKind.StateChanged,
        State = console.LastKnownState,
        PreviousState = previousState,
        Reachability = console.Reachability,
    };
}
