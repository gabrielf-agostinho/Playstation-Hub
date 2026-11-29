namespace PlayStationHub.Infrastructure.Paths;

/// <summary>
/// Locations where the hub keeps its files. Persistent data, configuration, logs, cache and temporary
/// files are kept apart so that updates or cache cleanups never touch user data.
/// </summary>
public sealed record HubPaths(string Data, string Config, string Logs, string Cache, string Temp)
{
    public const string HomeEnvironmentVariable = "PSHUB_HOME";
    public const string PortableMarkerFileName = ".portable";

    private const string LinuxDirectoryName = "playstation-hub";
    private const string WindowsDirectoryName = "PlayStationHub";

    public string DatabaseFile => Path.Combine(Data, "playstation-hub.db");

    public string DataProtectionKeys => Path.Combine(Data, "keys");

    public string Certificates => Path.Combine(Data, "certs");

    public string HostSettingsFile => Path.Combine(Config, "hub.json");

    public static HubPaths ResolveForCurrentProcess() => Resolve(
        Environment.GetEnvironmentVariable,
        AppContext.BaseDirectory,
        OperatingSystem.IsWindows(),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary>
    /// Resolution order: explicit <c>PSHUB_HOME</c>, portable installation (a <c>.portable</c> marker next to
    /// the backend or in its parent folder), then the operating system's per-user conventions.
    /// </summary>
    public static HubPaths Resolve(Func<string, string?> getEnvironmentVariable, string appBaseDirectory, bool isWindows, string userHome)
    {
        ArgumentNullException.ThrowIfNull(getEnvironmentVariable);

        var explicitHome = getEnvironmentVariable(HomeEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(explicitHome))
        {
            return FromRoot(Path.GetFullPath(explicitHome));
        }

        var portableRoot = FindPortableRoot(appBaseDirectory);
        if (portableRoot is not null)
        {
            return FromRoot(portableRoot);
        }

        return isWindows ? ForWindows(getEnvironmentVariable, userHome) : ForLinux(getEnvironmentVariable, userHome);
    }

    public void EnsureCreated()
    {
        foreach (var directory in new[] { Data, Config, Logs, Cache, Temp, DataProtectionKeys, Certificates })
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static HubPaths FromRoot(string root) => new(
        Path.Combine(root, "data"),
        Path.Combine(root, "config"),
        Path.Combine(root, "logs"),
        Path.Combine(root, "cache"),
        Path.Combine(root, "temp"));

    private static string? FindPortableRoot(string appBaseDirectory)
    {
        var baseDirectory = new DirectoryInfo(appBaseDirectory);
        foreach (var candidate in new[] { baseDirectory, baseDirectory.Parent })
        {
            if (candidate is not null && File.Exists(Path.Combine(candidate.FullName, PortableMarkerFileName)))
            {
                return candidate.FullName;
            }
        }

        return null;
    }

    private static HubPaths ForLinux(Func<string, string?> getEnvironmentVariable, string userHome)
    {
        string XdgDirectory(string variable, string fallback)
        {
            var value = getEnvironmentVariable(variable);
            var baseDirectory = string.IsNullOrWhiteSpace(value) || !Path.IsPathRooted(value)
                ? Path.Combine(userHome, fallback)
                : value;
            return Path.Combine(baseDirectory, LinuxDirectoryName);
        }

        var cache = XdgDirectory("XDG_CACHE_HOME", ".cache");
        return new HubPaths(
            XdgDirectory("XDG_DATA_HOME", Path.Combine(".local", "share")),
            XdgDirectory("XDG_CONFIG_HOME", ".config"),
            Path.Combine(XdgDirectory("XDG_STATE_HOME", Path.Combine(".local", "state")), "logs"),
            cache,
            Path.Combine(cache, "tmp"));
    }

    private static HubPaths ForWindows(Func<string, string?> getEnvironmentVariable, string userHome)
    {
        var localAppData = getEnvironmentVariable("LOCALAPPDATA");
        var root = Path.Combine(
            string.IsNullOrWhiteSpace(localAppData) ? Path.Combine(userHome, "AppData", "Local") : localAppData,
            WindowsDirectoryName);
        return FromRoot(root);
    }
}
