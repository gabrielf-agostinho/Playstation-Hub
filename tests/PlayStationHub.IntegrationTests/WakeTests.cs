using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class WakeTests
{
    [Fact]
    public async Task Paired_console_in_rest_mode_is_woken_and_the_result_is_recorded()
    {
        var probe = new FakeConsoleProbe(new ProbeResult(ConsolePowerState.Standby, "1A2B3C4D5E6F", null));
        var waker = new FakeConsoleWaker();
        waker.OnWake = () => probe.Result = new ProbeResult(ConsolePowerState.On, "1A2B3C4D5E6F", null);
        await using var host = await HubTestHost.StartAsync(services: s =>
        {
            s.AddSingleton<IConsoleProbe>(probe);
            s.AddSingleton<IConsoleWaker>(waker);
        });
        using var client = await SignedInClientAsync(host);
        var id = await RegisterPairedAsync(client);
        await client.PostJsonAsync($"/api/consoles/{id}/check", new { });

        var response = await client.PostJsonAsync($"/api/consoles/{id}/wake", new { });
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("succeeded", result.GetProperty("outcome").GetString());
        Assert.Equal("online", result.GetProperty("console").GetProperty("status").GetProperty("state").GetString());
        var (ip, credential) = Assert.Single(waker.Sent);
        Assert.Equal("192.168.1.20", ip);
        Assert.Equal(0xA1B2C3D4UL, credential);

        var history = await client.Http.GetFromJsonAsync<JsonElement>("/api/consoles/history", TestContext.Current.CancellationToken);
        var kinds = history.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("kind").GetString()).ToList();
        Assert.Contains("wakeRequested", kinds);
        Assert.Contains("wakeSucceeded", kinds);
    }

    [Fact]
    public async Task Console_that_is_already_on_is_not_sent_a_wake_request()
    {
        var waker = new FakeConsoleWaker();
        await using var host = await HubTestHost.StartAsync(services: s =>
        {
            s.AddSingleton<IConsoleProbe>(new FakeConsoleProbe(new ProbeResult(ConsolePowerState.On, "1A2B3C4D5E6F", null)));
            s.AddSingleton<IConsoleWaker>(waker);
        });
        using var client = await SignedInClientAsync(host);
        var id = await RegisterPairedAsync(client);
        await client.PostJsonAsync($"/api/consoles/{id}/check", new { });

        var result = await (await client.PostJsonAsync($"/api/consoles/{id}/wake", new { })).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        Assert.Equal("alreadyOn", result.GetProperty("outcome").GetString());
        Assert.Empty(waker.Sent);
    }

    [Fact]
    public async Task Unpaired_console_cannot_be_woken()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        var console = await (await client.PostJsonAsync("/api/consoles", TestData.Console())).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);

        var response = await client.PostJsonAsync($"/api/consoles/{console!.Id}/wake", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("pairing"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostJsonAsync($"/api/consoles/{Guid.NewGuid()}/wake", new { })).StatusCode);
    }

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        return client;
    }

    private static async Task<Guid> RegisterPairedAsync(HubClient client)
    {
        var console = await (await client.PostJsonAsync("/api/consoles", TestData.Console(hostId: "1A2B3C4D5E6F"))).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);
        var paired = await client.PostJsonAsync($"/api/consoles/{console!.Id}/pairing/chiaki", new { macAddress = "1A:2B:3C:4D:5E:6F", content = TestData.ChiakiConfig });
        Assert.Equal(HttpStatusCode.OK, paired.StatusCode);
        return console.Id;
    }
}
