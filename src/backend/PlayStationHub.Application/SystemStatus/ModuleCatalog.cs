namespace PlayStationHub.Application.SystemStatus;

public enum ModuleAvailability
{
    Available = 0,
    NotImplemented = 1,
}

public sealed record ModuleStatus(string Key, string Name, ModuleAvailability Availability, int PlannedPhase);

/// <summary>
/// Declares which functional modules exist in this build, so the UI never presents a module
/// that has no backend implementation as if it were working.
/// </summary>
public static class ModuleCatalog
{
    public static IReadOnlyList<ModuleStatus> Modules { get; } =
    [
        new("dashboard", "Dashboard", ModuleAvailability.Available, 1),
        new("settings", "Settings", ModuleAvailability.Available, 1),
        new("console", "Console", ModuleAvailability.NotImplemented, 2),
        new("remote-play", "Remote Play", ModuleAvailability.NotImplemented, 3),
        new("psn", "PlayStation Network", ModuleAvailability.NotImplemented, 4),
        new("games", "Games", ModuleAvailability.NotImplemented, 4),
        new("achievements", "Achievements", ModuleAvailability.NotImplemented, 4),
        new("automation", "Automation", ModuleAvailability.NotImplemented, 5),
        new("assistant", "AI Assistant", ModuleAvailability.NotImplemented, 6),
    ];
}
