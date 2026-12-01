using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.IntegrationTests.Infrastructure;

/// <summary>Stands in for Chiaki-ng: no process is started; tests decide when and how the "client" exits.</summary>
public sealed class FakeRemotePlayClient : IRemotePlayClient
{
    private readonly List<RemotePlayLaunch> _launches = [];

    public IReadOnlyList<RemotePlayLaunch> Launches => _launches;

    public FakeRemotePlayProcess? Last { get; private set; }

    /// <summary>When set, the process prints this line and exits immediately with the code.</summary>
    public (int ExitCode, string Output)? ExitImmediately { get; set; }

    public List<(int ProcessId, DateTimeOffset StartedAt)> Terminated { get; } = [];

    public IRemotePlayProcess Launch(RemotePlayLaunch launch, Action<string> onOutput)
    {
        _launches.Add(launch);
        Last = new FakeRemotePlayProcess(4242 + _launches.Count);
        if (ExitImmediately is { } exit)
        {
            onOutput(exit.Output);
            Last.Exit(exit.ExitCode);
        }

        return Last;
    }

    public bool TryTerminateLeftover(int processId, DateTimeOffset processStartedAt)
    {
        Terminated.Add((processId, processStartedAt));
        return true;
    }
}

public sealed class FakeRemotePlayProcess(int processId) : IRemotePlayProcess
{
    private readonly TaskCompletionSource<int> _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int ProcessId { get; } = processId;

    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;

    public Task<int> Exited => _exited.Task;

    public bool StopRequested { get; private set; }

    public void Exit(int code) => _exited.TrySetResult(code);

    /// <summary>Behaves like Chiaki-ng closing its window on SIGTERM.</summary>
    public Task StopAsync(TimeSpan grace, CancellationToken cancellationToken)
    {
        StopRequested = true;
        Exit(0);
        return Task.CompletedTask;
    }

    public void Kill() => Exit(137);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class FakeChiakiInstallationDetector(ChiakiInstallation? installation, bool graphical = true) : IChiakiInstallationDetector
{
    public static readonly ChiakiInstallation Flatpak =
        new(ChiakiInstallationKind.Flatpak, "flatpak", ["run", "io.github.streetpea.Chiaki4deck"], "Flatpak (io.github.streetpea.Chiaki4deck)", "1.10.1", false);

    public Task<ChiakiInstallation?> FindAsync(string? customExecutablePath, CancellationToken cancellationToken) => Task.FromResult(installation);

    public string? ValidateCustomExecutable(string path) => path.EndsWith("missing", StringComparison.Ordinal) ? "Arquivo não encontrado." : null;

    public bool HasGraphicalSession() => graphical;
}
