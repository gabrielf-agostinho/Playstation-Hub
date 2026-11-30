using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Pairing;

namespace PlayStationHub.Domain.Consoles;

/// <summary>A PlayStation console the hub knows about.</summary>
public sealed class GameConsole
{
    public const int NameMaxLength = 40;

    private GameConsole()
    {
        Name = string.Empty;
        IpAddress = string.Empty;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    /// <summary>IPv4 address in dotted notation. Discovery and wake (DDP) only work over IPv4.</summary>
    public string IpAddress { get; private set; }

    /// <summary>Normalized as <c>AA:BB:CC:DD:EE:FF</c>; optional.</summary>
    public string? MacAddress { get; private set; }

    /// <summary>The console's DDP <c>host-id</c> (12 uppercase hex digits); optional.</summary>
    public string? HostId { get; private set; }

    public DateTimeOffset? LastCheckedAt { get; private set; }

    public NetworkReachability Reachability { get; private set; }

    /// <summary>State established by the last check, before freshness is considered.</summary>
    public ConsoleState LastKnownState { get; private set; }

    /// <summary>The console answered with a host-id different from the registered one.</summary>
    public bool IdentityMismatch { get; private set; }

    /// <summary>Last time this console itself answered the discovery protocol.</summary>
    public DateTimeOffset? LastSeenAt { get; private set; }

    public DateTimeOffset? StateChangedAt { get; private set; }

    public const int AppNameMaxLength = 120;
    public const int TitleIdMaxLength = 16;

    /// <summary>Title running at the last check; null when none was reported or the console was not on.</summary>
    public string? RunningAppName { get; private set; }

    public string? RunningAppTitleId { get; private set; }

    /// <summary>Last title seen running, kept after the console stops reporting it.</summary>
    public string? LastActivityName { get; private set; }

    public DateTimeOffset? LastActivityAt { get; private set; }

    /// <summary>Remote Play registration, required to wake the console.</summary>
    public ConsolePairing? Pairing { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static GameConsole Register(string name, string ipAddress, string? macAddress, string? hostId, DateTimeOffset now)
    {
        var console = new GameConsole
        {
            Id = Guid.CreateVersion7(now),
            CreatedAt = now,
        };
        console.Update(name, ipAddress, macAddress, hostId, now);
        return console;
    }

    public void Update(string name, string ipAddress, string? macAddress, string? hostId, DateTimeOffset now)
    {
        var ip = ConsoleIdentifiers.NormalizeIpAddress(ipAddress);
        var id = ConsoleIdentifiers.NormalizeHostId(hostId);
        Name = NormalizeName(name);
        MacAddress = ConsoleIdentifiers.NormalizeMacAddress(macAddress);

        // Evidence gathered for another address or identity says nothing about the console as now registered.
        if (ip != IpAddress || id != HostId)
        {
            StateChangedAt = LastCheckedAt is null ? StateChangedAt : now;
            LastCheckedAt = null;
            Reachability = NetworkReachability.Unknown;
            LastKnownState = ConsoleState.Unknown;
            IdentityMismatch = false;
            RunningAppName = null;
            RunningAppTitleId = null;
        }

        IpAddress = ip;
        HostId = id;
        UpdatedAt = now;
    }

    /// <summary>
    /// Applies the evidence of a check. Returns whether the observed state or reachability changed;
    /// evidence merely expiring (stale) and being refreshed with the same result is not a change.
    /// </summary>
    public bool RecordCheck(ConsoleCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);

        var previousState = LastKnownState;
        var previousReachability = Reachability;

        var answeredDdp = check.ReportedPowerState is not null;
        IdentityMismatch = answeredDdp && HostId is not null && check.ReportedHostId is not null && check.ReportedHostId != HostId;
        Reachability = answeredDdp || check.AnsweredPing == true
            ? NetworkReachability.Reachable
            : check.AnsweredPing == false ? NetworkReachability.Unreachable : NetworkReachability.Unknown;

        LastKnownState = (answeredDdp, IdentityMismatch, check.ReportedPowerState, Reachability) switch
        {
            (true, true, _, _) => ConsoleState.Unknown,
            (true, false, ConsolePowerState.On, _) => ConsoleState.Online,
            (true, false, ConsolePowerState.Standby, _) => ConsoleState.Standby,
            (false, _, _, NetworkReachability.Unreachable) => ConsoleState.Offline,
            _ => ConsoleState.Unknown,
        };

        if (answeredDdp && !IdentityMismatch)
        {
            LastSeenAt = check.CheckedAt;
        }

        var running = LastKnownState == ConsoleState.Online ? Truncate(check.RunningAppName, AppNameMaxLength) : null;
        RunningAppName = running;
        RunningAppTitleId = running is null ? null : Truncate(check.RunningAppTitleId, TitleIdMaxLength);
        if (running is not null)
        {
            LastActivityName = running;
            LastActivityAt = check.CheckedAt;
        }

        LastCheckedAt = check.CheckedAt;
        var changed = LastKnownState != previousState || Reachability != previousReachability;
        if (changed)
        {
            StateChangedAt = check.CheckedAt;
        }

        return changed;
    }

    public void Pair(ConsolePairing pairing, DateTimeOffset now)
    {
        Pairing = pairing ?? throw new ArgumentNullException(nameof(pairing));
        UpdatedAt = now;
    }

    public void Unpair(DateTimeOffset now)
    {
        Pairing = null;
        UpdatedAt = now;
    }

    /// <summary>The state to show at <paramref name="now"/>: the last known one while fresh, otherwise stale.</summary>
    public ConsoleState StateAt(DateTimeOffset now, TimeSpan freshnessWindow)
    {
        if (LastCheckedAt is not { } checkedAt)
        {
            return ConsoleState.Unknown;
        }

        return now - checkedAt > freshnessWindow ? ConsoleState.Stale : LastKnownState;
    }

    private static string? Truncate(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length > maxLength ? value[..maxLength] : value;

    private static string NormalizeName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainValidationException(nameof(Name), "O nome do console é obrigatório.");
        }

        if (trimmed.Length > NameMaxLength)
        {
            throw new DomainValidationException(nameof(Name), $"O nome do console deve ter no máximo {NameMaxLength} caracteres.");
        }

        return trimmed;
    }
}
