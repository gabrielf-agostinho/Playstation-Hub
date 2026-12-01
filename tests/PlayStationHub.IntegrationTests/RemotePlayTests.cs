using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class RemotePlayTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Status_explains_everything_that_is_missing()
    {
        await using var host = await HubTestHost.StartAsync(services: s =>
            s.AddSingleton<IChiakiInstallationDetector>(new FakeChiakiInstallationDetector(null, graphical: false)));
        using var client = await SignedInClientAsync(host);
        await client.PostJsonAsync("/api/consoles", TestData.Console());

        var status = await client.Http.GetFromJsonAsync<JsonElement>("/api/remote-play/status", TestContext.Current.CancellationToken);
        var problems = status.GetProperty("consoles")[0].GetProperty("problems").EnumerateArray().Select(p => p.GetProperty("code").GetString()).ToList();

        Assert.Equal(JsonValueKind.Null, status.GetProperty("installation").ValueKind);
        Assert.False(status.GetProperty("graphicalSession").GetBoolean());
        Assert.Equal(["clientNotInstalled", "noGraphicalSession", "consoleIdentityMissing"], problems);
        Assert.False(status.GetProperty("consoles")[0].GetProperty("ready").GetBoolean());

        var start = await client.PostJsonAsync("/api/remote-play/sessions", new { consoleId = status.GetProperty("consoles")[0].GetProperty("consoleId").GetGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, start.StatusCode);
    }

    [Fact]
    public async Task Session_is_started_with_the_chiaki_registration_and_stopped_on_request()
    {
        var remotePlay = new FakeRemotePlayClient();
        await using var host = await ReadyHostAsync(remotePlay);
        using var client = await SignedInClientAsync(host);
        var consoleId = await RegisterConsoleAsync(client);

        var status = await client.Http.GetFromJsonAsync<JsonElement>("/api/remote-play/status", TestContext.Current.CancellationToken);
        var readiness = status.GetProperty("consoles")[0];
        Assert.True(readiness.GetProperty("ready").GetBoolean());
        Assert.Equal("PS5-123", readiness.GetProperty("clientRegistration").GetString());
        Assert.Equal("1.10.1", status.GetProperty("installation").GetProperty("version").GetString());

        await using var connection = client.CreateEventsConnection();
        var ended = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>("RemotePlaySessionChanged", s =>
        {
            if (s.GetProperty("state").GetString() is "ended" or "failed")
            {
                ended.TrySetResult(s);
            }
        });
        await connection.StartAsync(TestContext.Current.CancellationToken);

        var started = await client.PostJsonAsync("/api/remote-play/sessions", new { consoleId });
        var session = await started.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        Assert.Equal("starting", session.GetProperty("state").GetString());
        var launch = Assert.Single(remotePlay.Launches);
        Assert.Equal("PS5-123", launch.Registration);
        Assert.Equal("192.168.1.20", launch.IpAddress);

        var busy = await client.PostJsonAsync("/api/remote-play/sessions", new { consoleId });
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);

        var stop = await client.PostJsonAsync($"/api/remote-play/sessions/{session.GetProperty("id").GetGuid()}/stop", new { });
        Assert.Equal(HttpStatusCode.NoContent, stop.StatusCode);
        var final = await ended.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal("ended", final.GetProperty("state").GetString());
        Assert.True(final.GetProperty("stoppedByUser").GetBoolean());
        Assert.True(remotePlay.Last!.StopRequested);

        var history = await client.Http.GetFromJsonAsync<JsonElement>("/api/remote-play/sessions", TestContext.Current.CancellationToken);
        Assert.Equal(1, history.GetProperty("total").GetInt32());
        Assert.Equal("PS5 da sala", history.GetProperty("items")[0].GetProperty("consoleName").GetString());
    }

    [Fact]
    public async Task Client_that_quits_with_an_error_is_reported_as_failed_with_a_clear_message()
    {
        var remotePlay = new FakeRemotePlayClient { ExitImmediately = (1, "No configuration found for 'PS5-123'") };
        await using var host = await ReadyHostAsync(remotePlay);
        using var client = await SignedInClientAsync(host);
        var consoleId = await RegisterConsoleAsync(client);

        await client.PostJsonAsync("/api/remote-play/sessions", new { consoleId });
        var session = await WaitForHistoryAsync(client);

        Assert.Equal("failed", session.GetProperty("state").GetString());
        Assert.Equal(1, session.GetProperty("exitCode").GetInt32());
        Assert.Contains("não encontrou o registro", session.GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Session_left_open_by_a_crashed_hub_is_closed_at_startup()
    {
        var root = Directory.CreateTempSubdirectory("pshub-it-").FullName;
        try
        {
            var processStartedAt = DateTimeOffset.UtcNow.AddMinutes(-3);
            await using (var crashed = await ReadyHostAsync(new FakeRemotePlayClient(), root))
            {
                using var client = await SignedInClientAsync(crashed);
                var consoleId = await RegisterConsoleAsync(client);

                // What a hub killed mid-session leaves behind: a session row that was never finished.
                using var scope = crashed.App.Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<IRemotePlaySessionRepository>()
                    .Add(PlayStationHub.Domain.RemotePlay.RemotePlaySession.Start(consoleId, "Chiaki-ng (Flatpak)", 31337, processStartedAt, processStartedAt));
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var restartedClient = new FakeRemotePlayClient();
            await using var restarted = await ReadyHostAsync(restartedClient, root);
            using var remote = await SignedInClientAsync(restarted);
            var session = await WaitForHistoryAsync(remote);

            Assert.Equal("interrupted", session.GetProperty("state").GetString());
            var (processId, startedAt) = Assert.Single(restartedClient.Terminated);
            Assert.Equal(31337, processId);
            Assert.Equal(processStartedAt.UtcTicks, startedAt.UtcTicks);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task<HubTestHost> ReadyHostAsync(FakeRemotePlayClient remotePlay, string? root = null)
    {
        root ??= Directory.CreateTempSubdirectory("pshub-it-").FullName;
        Directory.CreateDirectory(Path.Combine(root, "chiaki"));
        await File.WriteAllTextAsync(Path.Combine(root, "chiaki", "Chiaki.conf"), TestData.ChiakiConfig, TestContext.Current.CancellationToken);
        return await HubTestHost.StartAsync(root, services: s =>
        {
            s.AddSingleton<IRemotePlayClient>(remotePlay);
            s.AddSingleton<IChiakiInstallationDetector>(new FakeChiakiInstallationDetector(FakeChiakiInstallationDetector.Flatpak));
        });
    }

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        var setup = await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        if (setup.StatusCode != HttpStatusCode.NoContent)
        {
            await client.PostJsonAsync("/api/auth/login", new { password = TestData.Password });
        }

        return client;
    }

    private static async Task<Guid> RegisterConsoleAsync(HubClient client) =>
        (await (await client.PostJsonAsync("/api/consoles", TestData.Console(hostId: "1A2B3C4D5E6F"))).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken))!.Id;

    private static async Task<JsonElement> WaitForHistoryAsync(HubClient client)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (true)
        {
            var history = await client.Http.GetFromJsonAsync<JsonElement>("/api/remote-play/sessions", TestContext.Current.CancellationToken);
            var items = history.GetProperty("items");
            if (items.GetArrayLength() > 0 && items[0].GetProperty("state").GetString() is not ("starting" or "active"))
            {
                return items[0];
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The session did not finish.");
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
