namespace PlayStationHub.IntegrationTests.Infrastructure;

public sealed record SessionResponse(bool Authenticated, string? Method, bool SetupRequired, bool SetupAllowed, bool DesktopMode);

public sealed record PreferencesResponse(string HubName, string AccentColor, bool ReduceMotion, bool SidebarCollapsed);

public sealed record HostSettingsResponse(string ListenAddress, int Port, bool UseHttps, bool IsLoopbackOnly, string ActiveListenAddress, bool RestartRequired);

public sealed record ConsoleResponse(Guid Id, string Name, string IpAddress, string? MacAddress, string? HostId);

public sealed record ValidationProblem(string? Detail, Dictionary<string, string[]>? Errors);

public static class TestData
{
    public const string Password = "integration-pass";

    public static object Preferences(string hubName = "Sala", string accent = "violet") =>
        new { hubName, accentColor = accent, reduceMotion = true, sidebarCollapsed = false };

    public static object Console(string name = "PS5 da sala", string ipAddress = "192.168.1.20", string? macAddress = null, string? hostId = null) =>
        new { name, ipAddress, macAddress, hostId };
}
