using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Application.Consoles.Discovery;

/// <summary>A console that answered a discovery request. Fields the console did not send stay null.</summary>
public sealed record DiscoveredConsole(
    string IpAddress,
    string? HostId,
    string? HostName,
    string? HostType,
    ConsolePowerState PowerState,
    string? SystemVersion,
    string? RunningAppName = null,
    string? RunningAppTitleId = null);
