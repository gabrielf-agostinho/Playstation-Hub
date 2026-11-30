namespace PlayStationHub.Domain.Consoles;

/// <summary>What the hub can honestly say about a console. Every value except <see cref="Unknown"/> needs evidence.</summary>
public enum ConsoleState
{
    /// <summary>Never checked, or the last check could not tell (e.g. another device answers at the address).</summary>
    Unknown = 0,

    /// <summary>The console answered discovery as awake.</summary>
    Online = 1,

    /// <summary>The console answered discovery as in rest mode.</summary>
    Standby = 2,

    /// <summary>Nothing answered at the address: off, in rest mode without network, or not on the network.</summary>
    Offline = 3,

    /// <summary>The last evidence is older than the freshness window.</summary>
    Stale = 4,
}

/// <summary>Whether anything answered at the console's address, independently of what the console reported.</summary>
public enum NetworkReachability
{
    Unknown = 0,
    Reachable = 1,
    Unreachable = 2,
}
