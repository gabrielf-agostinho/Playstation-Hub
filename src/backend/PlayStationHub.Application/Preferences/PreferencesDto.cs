using PlayStationHub.Domain.Preferences;

namespace PlayStationHub.Application.Preferences;

public sealed record PreferencesDto(
    string HubName,
    AccentColor AccentColor,
    bool ReduceMotion,
    bool SidebarCollapsed,
    DateTimeOffset UpdatedAt)
{
    public static PreferencesDto From(UserPreferences preferences) => new(
        preferences.HubName,
        preferences.AccentColor,
        preferences.ReduceMotion,
        preferences.SidebarCollapsed,
        preferences.UpdatedAt);
}

public sealed record UpdatePreferencesCommand(
    string HubName,
    AccentColor AccentColor,
    bool ReduceMotion,
    bool SidebarCollapsed);
