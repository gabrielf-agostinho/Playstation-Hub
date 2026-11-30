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

    /// <summary>Chiaki-ng settings with one PS5 (MAC 1A:2B:3C:4D:5E:6F, regist key "a1b2c3d4", rp key 0x01..0x10).</summary>
    public const string ChiakiConfig = "[registered_hosts]\n1\\rp_key=@ByteArray(\\x1\\x2\\x3\\x4\\x5\\x6\\a\\b\\t\\n\\v\\f\\r\\xe\\xf\\x10)\n1\\rp_key_type=2\n1\\rp_regist_key=@ByteArray(a1b2c3d4\\0\\0\\0\\0\\0\\0\\0\\0)\n1\\server_mac=@ByteArray(\\x1a+<M^o)\n1\\server_nickname=PS5-123\n1\\target=1000100\nsize=1\n";

    public static object Console(string name = "PS5 da sala", string ipAddress = "192.168.1.20", string? macAddress = null, string? hostId = null) =>
        new { name, ipAddress, macAddress, hostId };
}
