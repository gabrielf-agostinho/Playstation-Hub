using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Application.Preferences;
using PlayStationHub.Application.Psn;
using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Application.Sync;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.UnitTests.Application;

public sealed class ConsoleDiscoveryServiceTests
{
    private static readonly DiscoveredConsole Ps5 = new("192.168.1.40", "1A2B3C4D5E6F", "PS5-123", "PS5", ConsolePowerState.Standby, null);

    [Fact]
    public async Task Scan_reports_progress_and_completion()
    {
        var client = new ScriptedClient();
        var events = new RecordingPublisher();
        using var service = new ConsoleDiscoveryService(client, events, TimeProvider.System, NullLogger<ConsoleDiscoveryService>.Instance);

        var started = await service.StartAsync(TestContext.Current.CancellationToken);
        await client.Found(Ps5);
        await client.Found(Ps5 with { IpAddress = "192.168.1.41" });
        client.Finish();
        var finished = await events.WaitForAsync(DiscoveryStatus.Completed);

        Assert.Equal(DiscoveryStatus.Running, started.Status);
        Assert.Equal(Ps5, Assert.Single(finished.Consoles));
        Assert.NotNull(finished.FinishedAt);
        Assert.Equal(finished, service.Current);
    }

    [Fact]
    public async Task Starting_while_running_returns_the_current_scan()
    {
        var client = new ScriptedClient();
        using var service = new ConsoleDiscoveryService(client, new RecordingPublisher(), TimeProvider.System, NullLogger<ConsoleDiscoveryService>.Instance);

        var first = await service.StartAsync(TestContext.Current.CancellationToken);
        await client.Started;
        var second = await service.StartAsync(TestContext.Current.CancellationToken);

        Assert.Same(first, second);
        Assert.Equal(1, client.Runs);
        client.Finish();
    }

    [Fact]
    public async Task Cancel_ends_the_scan_as_cancelled()
    {
        var events = new RecordingPublisher();
        using var service = new ConsoleDiscoveryService(new ScriptedClient(), events, TimeProvider.System, NullLogger<ConsoleDiscoveryService>.Instance);
        await service.StartAsync(TestContext.Current.CancellationToken);

        service.Cancel();

        Assert.Equal(DiscoveryStatus.Cancelled, (await events.WaitForAsync(DiscoveryStatus.Cancelled)).Status);
    }

    [Fact]
    public async Task Network_failure_is_reported_with_its_message()
    {
        var client = new ScriptedClient();
        var events = new RecordingPublisher();
        using var service = new ConsoleDiscoveryService(client, events, TimeProvider.System, NullLogger<ConsoleDiscoveryService>.Instance);
        await service.StartAsync(TestContext.Current.CancellationToken);

        client.Fail(new ConsoleNetworkException("sem rede"));
        var failed = await events.WaitForAsync(DiscoveryStatus.Failed);

        Assert.Equal("sem rede", failed.Error);
    }

    private sealed class ScriptedClient : IConsoleDiscoveryClient
    {
        private readonly TaskCompletionSource _end = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<Func<DiscoveredConsole, Task>> _callback = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Runs { get; private set; }

        /// <summary>The service starts scans on a background task; tests wait for it before asserting.</summary>
        public Task Started => _callback.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public async Task DiscoverAsync(TimeSpan duration, Func<DiscoveredConsole, Task> onFound, CancellationToken cancellationToken)
        {
            Runs++;
            _callback.TrySetResult(onFound);
            await _end.Task.WaitAsync(cancellationToken);
        }

        public async Task Found(DiscoveredConsole console) => await (await _callback.Task.WaitAsync(TimeSpan.FromSeconds(5)))(console);

        public void Finish() => _end.TrySetResult();

        public void Fail(Exception exception) => _end.TrySetException(exception);
    }

    private sealed class RecordingPublisher : IHubEventPublisher
    {
        private readonly ConcurrentQueue<DiscoverySnapshot> _snapshots = new();

        public async Task<DiscoverySnapshot> WaitForAsync(DiscoveryStatus status)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                if (_snapshots.LastOrDefault(s => s.Status == status) is { } snapshot)
                {
                    return snapshot;
                }

                await Task.Delay(10);
            }

            throw new TimeoutException($"No {status} snapshot was published.");
        }

        public Task DiscoveryChangedAsync(DiscoverySnapshot discovery, CancellationToken cancellationToken)
        {
            _snapshots.Enqueue(discovery);
            return Task.CompletedTask;
        }

        public Task PreferencesChangedAsync(PreferencesDto preferences, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task HostSettingsChangedAsync(HostSettingsDto settings, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ConsoleAddedAsync(ConsoleDto console, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ConsoleUpdatedAsync(ConsoleDto console, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ConsoleRemovedAsync(Guid consoleId, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ConsoleStatusChangedAsync(ConsoleDto console, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task MonitoringSettingsChangedAsync(MonitoringSettingsDto settings, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RemotePlaySessionChangedAsync(RemotePlaySessionDto session, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RemotePlaySettingsChangedAsync(RemotePlaySettingsDto settings, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PsnAccountChangedAsync(PsnAccountDto? account, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task GamesChangedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task TrophiesChangedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PsnSyncChangedAsync(PsnSyncSnapshot sync, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
