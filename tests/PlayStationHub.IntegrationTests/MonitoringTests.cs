using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class MonitoringTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Check_on_demand_records_the_reported_state_and_broadcasts_it()
    {
        var probe = new FakeConsoleProbe(new ProbeResult(ConsolePowerState.Standby, "1A2B3C4D5E6F", null));
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleProbe>(probe));
        using var client = await SignedInClientAsync(host);
        var console = await RegisterAsync(client);

        Assert.Equal("unknown", console.GetProperty("status").GetProperty("state").GetString());

        await using var connection = client.CreateEventsConnection();
        var pushed = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>("ConsoleStatusChanged", c => pushed.TrySetResult(c));
        await connection.StartAsync(TestContext.Current.CancellationToken);

        var response = await client.PostJsonAsync($"/api/consoles/{console.GetProperty("id").GetGuid()}/check", new { });
        var status = (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("standby", status.GetProperty("state").GetString());
        Assert.Equal("reachable", status.GetProperty("reachability").GetString());
        Assert.NotEqual(JsonValueKind.Null, status.GetProperty("lastSeenAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, status.GetProperty("expiresAt").ValueKind);
        var broadcast = await pushed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal("standby", broadcast.GetProperty("status").GetProperty("state").GetString());
    }

    [Fact]
    public async Task No_answer_at_all_is_offline_but_an_unrelated_device_is_unknown()
    {
        var probe = new FakeConsoleProbe(new ProbeResult(null, null, AnsweredPing: false));
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleProbe>(probe));
        using var client = await SignedInClientAsync(host);
        var id = (await RegisterAsync(client)).GetProperty("id").GetGuid();

        var offline = await CheckAsync(client, id);
        probe.Result = new ProbeResult(null, null, AnsweredPing: true);
        var somethingElse = await CheckAsync(client, id);

        Assert.Equal("offline", offline.GetProperty("state").GetString());
        Assert.Equal("unreachable", offline.GetProperty("reachability").GetString());
        Assert.Equal("unknown", somethingElse.GetProperty("state").GetString());
        Assert.Equal("reachable", somethingElse.GetProperty("reachability").GetString());
    }

    [Fact]
    public async Task Running_title_is_reported_as_activity()
    {
        var probe = new FakeConsoleProbe(new ProbeResult(ConsolePowerState.On, "1A2B3C4D5E6F", null, "Astro Bot", "PPSA01234_00"));
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleProbe>(probe));
        using var client = await SignedInClientAsync(host);
        var id = (await RegisterAsync(client)).GetProperty("id").GetGuid();

        var status = await CheckAsync(client, id);

        Assert.Equal("Astro Bot", status.GetProperty("runningAppName").GetString());
        Assert.Equal("Astro Bot", status.GetProperty("lastActivityName").GetString());
        Assert.NotEqual(JsonValueKind.Null, status.GetProperty("lastActivityAt").ValueKind);
    }

    [Fact]
    public async Task Checking_an_unknown_console_returns_not_found()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostJsonAsync($"/api/consoles/{Guid.NewGuid()}/check", new { })).StatusCode);
    }

    [Fact]
    public async Task Monitoring_settings_are_validated_and_saved()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);

        var defaults = await client.Http.GetFromJsonAsync<JsonElement>("/api/settings/monitoring", TestContext.Current.CancellationToken);
        var tooFast = await client.PutJsonAsync("/api/settings/monitoring", new { enabled = true, intervalSeconds = 5 });
        var saved = await client.PutJsonAsync("/api/settings/monitoring", new { enabled = true, intervalSeconds = 120 });
        var body = await saved.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        Assert.True(defaults.GetProperty("enabled").GetBoolean());
        Assert.Equal(30, defaults.GetProperty("intervalSeconds").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, tooFast.StatusCode);
        Assert.True((await tooFast.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("intervalSeconds"));
        Assert.Equal(240, body.GetProperty("freshnessWindowSeconds").GetInt32());
    }

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        return client;
    }

    private static async Task<JsonElement> RegisterAsync(HubClient client) =>
        await (await client.PostJsonAsync("/api/consoles", TestData.Console(hostId: "1A2B3C4D5E6F"))).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private static async Task<JsonElement> CheckAsync(HubClient client, Guid id) =>
        (await (await client.PostJsonAsync($"/api/consoles/{id}/check", new { })).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("status");
}
