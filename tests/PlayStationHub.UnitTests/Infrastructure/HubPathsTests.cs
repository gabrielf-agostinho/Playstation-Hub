using PlayStationHub.Infrastructure.Paths;

namespace PlayStationHub.UnitTests.Infrastructure;

public sealed class HubPathsTests : IDisposable
{
    private readonly string _temp = Directory.CreateTempSubdirectory("pshub-paths-").FullName;

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void Explicit_home_wins_over_everything()
    {
        var home = Path.Combine(_temp, "custom");
        var paths = HubPaths.Resolve(Env(("PSHUB_HOME", home)), _temp, isWindows: false, "/home/user");

        Assert.Equal(Path.Combine(home, "data"), paths.Data);
        Assert.Equal(Path.Combine(home, "config"), paths.Config);
        Assert.Equal(Path.Combine(home, "logs"), paths.Logs);
    }

    [Fact]
    public void Portable_marker_in_parent_folder_keeps_data_beside_the_application()
    {
        var root = Path.Combine(_temp, "PlayStationHub");
        var backend = Directory.CreateDirectory(Path.Combine(root, "backend")).FullName;
        File.WriteAllText(Path.Combine(root, HubPaths.PortableMarkerFileName), string.Empty);

        var paths = HubPaths.Resolve(Env(), backend, isWindows: false, "/home/user");

        Assert.Equal(Path.Combine(root, "data"), paths.Data);
        Assert.Equal(Path.Combine(root, "cache"), paths.Cache);
    }

    [Fact]
    public void Linux_defaults_follow_xdg_directories()
    {
        var paths = HubPaths.Resolve(Env(), _temp, isWindows: false, "/home/user");

        Assert.Equal("/home/user/.local/share/playstation-hub", paths.Data);
        Assert.Equal("/home/user/.config/playstation-hub", paths.Config);
        Assert.Equal("/home/user/.local/state/playstation-hub/logs", paths.Logs);
        Assert.Equal("/home/user/.cache/playstation-hub", paths.Cache);
        Assert.Equal("/home/user/.cache/playstation-hub/tmp", paths.Temp);
        Assert.Equal("/home/user/.local/share/playstation-hub/playstation-hub.db", paths.DatabaseFile);
    }

    [Fact]
    public void Linux_honours_absolute_xdg_overrides_and_ignores_relative_ones()
    {
        var paths = HubPaths.Resolve(
            Env(("XDG_DATA_HOME", "/data"), ("XDG_CONFIG_HOME", "relative/config")),
            _temp,
            isWindows: false,
            "/home/user");

        Assert.Equal("/data/playstation-hub", paths.Data);
        Assert.Equal("/home/user/.config/playstation-hub", paths.Config);
    }

    [Fact]
    public void Windows_defaults_live_under_local_app_data()
    {
        var localAppData = Path.Combine(_temp, "Local");
        var paths = HubPaths.Resolve(Env(("LOCALAPPDATA", localAppData)), _temp, isWindows: true, _temp);

        Assert.Equal(Path.Combine(localAppData, "PlayStationHub", "data"), paths.Data);
    }

    [Fact]
    public void EnsureCreated_creates_every_directory()
    {
        var paths = HubPaths.Resolve(Env(("PSHUB_HOME", Path.Combine(_temp, "home"))), _temp, false, _temp);

        paths.EnsureCreated();

        Assert.True(Directory.Exists(paths.Data));
        Assert.True(Directory.Exists(paths.DataProtectionKeys));
        Assert.True(Directory.Exists(paths.Temp));
    }

    private static Func<string, string?> Env(params (string Name, string Value)[] variables)
    {
        var map = variables.ToDictionary(v => v.Name, v => v.Value);
        return name => map.GetValueOrDefault(name);
    }
}
