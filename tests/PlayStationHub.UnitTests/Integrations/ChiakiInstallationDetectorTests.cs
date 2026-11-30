using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.RemotePlay;
using PlayStationHub.Integrations.Chiaki;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class ChiakiInstallationDetectorTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("pshub-chiaki-bin-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Native_executable_on_path_is_preferred()
    {
        var executable = CreateFile("chiaki", executable: true);
        var detector = Detector(new FakeRunner(null), path: _directory);

        var installation = await detector.FindAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(ChiakiInstallationKind.Native, installation!.Kind);
        Assert.Equal(executable, installation.FileName);
        Assert.Null(installation.Version);
        Assert.False(installation.IsCustom);
    }

    [Fact]
    public async Task Flatpak_is_detected_with_its_version()
    {
        var runner = new FakeRunner(new ProcessResult(0, "\nChiaki-ng - PlayStation Remote Play\n\n          ID: io.github.streetpea.Chiaki4deck\n     Version: 1.10.1\n      Branch: stable\n"));
        var detector = Detector(runner, path: _directory);

        var installation = await detector.FindAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(ChiakiInstallationKind.Flatpak, installation!.Kind);
        Assert.Equal("flatpak", installation.FileName);
        Assert.Equal(["run", "io.github.streetpea.Chiaki4deck"], installation.BaseArguments);
        Assert.Equal("1.10.1", installation.Version);
        Assert.Equal(["info", "io.github.streetpea.Chiaki4deck"], runner.LastArguments);
    }

    [Fact]
    public async Task Nothing_installed_is_reported_as_null()
    {
        Assert.Null(await Detector(new FakeRunner(new ProcessResult(1, "error: not installed")), path: _directory).FindAsync(null, TestContext.Current.CancellationToken));
        Assert.Null(await Detector(new FakeRunner(null), path: _directory).FindAsync(null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Custom_appimage_is_used_with_the_version_from_its_name()
    {
        var appImage = CreateFile("chiaki-ng-v1.9.8.AppImage_x86_64", executable: true);

        var installation = await Detector(new FakeRunner(null), path: _directory).FindAsync(appImage, TestContext.Current.CancellationToken);

        Assert.Equal(ChiakiInstallationKind.AppImage, installation!.Kind);
        Assert.Equal("1.9.8", installation.Version);
        Assert.True(installation.IsCustom);
    }

    [Fact]
    public void Custom_executable_is_validated_without_running_it()
    {
        var detector = Detector(new FakeRunner(null), path: _directory);

        Assert.Null(detector.ValidateCustomExecutable(CreateFile("ok", executable: true)));
        Assert.Contains("permissão de execução", detector.ValidateCustomExecutable(CreateFile("plain", executable: false)));
        Assert.Contains("não encontrado", detector.ValidateCustomExecutable(Path.Combine(_directory, "missing")));
        Assert.Contains("pasta", detector.ValidateCustomExecutable(_directory));
        Assert.Contains("caminho completo", detector.ValidateCustomExecutable("chiaki"));
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(":0", null, true)]
    [InlineData(null, "wayland-0", true)]
    public void Graphical_session_comes_from_the_environment(string? display, string? wayland, bool expected)
    {
        var detector = new ChiakiInstallationDetector(new FakeRunner(null), NullLogger<ChiakiInstallationDetector>.Instance)
        {
            GetEnvironmentVariable = name => name switch { "DISPLAY" => display, "WAYLAND_DISPLAY" => wayland, _ => null },
        };

        Assert.Equal(expected, detector.HasGraphicalSession());
    }

    [Theory]
    [InlineData(RemotePlayWindowMode.Window, new[] { "run", "app", "stream", "PS5-123", "192.168.1.40" })]
    [InlineData(RemotePlayWindowMode.Zoom, new[] { "run", "app", "--zoom", "stream", "PS5-123", "192.168.1.40" })]
    [InlineData(RemotePlayWindowMode.Fullscreen, new[] { "run", "app", "--fullscreen", "stream", "PS5-123", "192.168.1.40" })]
    public void Stream_options_come_before_the_command(RemotePlayWindowMode mode, string[] expected)
    {
        var installation = new ChiakiInstallation(ChiakiInstallationKind.Flatpak, "flatpak", ["run", "app"], "Flatpak", null, false);

        Assert.Equal(expected, ChiakiRemotePlayClient.Arguments(new RemotePlayLaunch(installation, "PS5-123", "192.168.1.40", mode)));
    }

    private static ChiakiInstallationDetector Detector(FakeRunner runner, string path) =>
        new(runner, NullLogger<ChiakiInstallationDetector>.Instance)
        {
            ExtraDirectories = [],
            GetEnvironmentVariable = name => name == "PATH" ? path : null,
        };

    private string CreateFile(string name, bool executable)
    {
        var file = Path.Combine(_directory, name);
        File.WriteAllText(file, "#!/bin/sh\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(file, executable ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute : UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        return file;
    }

    private sealed class FakeRunner(ProcessResult? result) : IProcessRunner
    {
        public IReadOnlyList<string>? LastArguments { get; private set; }

        public Task<ProcessResult?> RunAsync(string fileName, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
        {
            LastArguments = arguments;
            return Task.FromResult(result);
        }
    }
}
