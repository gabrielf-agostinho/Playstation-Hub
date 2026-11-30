using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class DiscoveryTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Discovery_results_are_broadcast_until_completion()
    {
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleDiscoveryClient>(new OneConsoleClient()));
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        await using var connection = client.CreateEventsConnection();
        var completed = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>("DiscoveryChanged", snapshot =>
        {
            if (snapshot.GetProperty("status").GetString() == "completed")
            {
                completed.TrySetResult(snapshot);
            }
        });
        await connection.StartAsync(TestContext.Current.CancellationToken);

        var start = await client.PostJsonAsync("/api/consoles/discovery", new { });
        var result = await completed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        var current = await client.Http.GetFromJsonAsync<JsonElement>("/api/consoles/discovery", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Accepted, start.StatusCode);
        var console = Assert.Single(result.GetProperty("consoles").EnumerateArray());
        Assert.Equal("192.168.1.40", console.GetProperty("ipAddress").GetString());
        Assert.Equal("standby", console.GetProperty("powerState").GetString());
        Assert.Equal("completed", current.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Discovery_requires_a_session()
    {
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleDiscoveryClient>(new OneConsoleClient()));
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostJsonAsync("/api/consoles/discovery", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/consoles/discovery")).StatusCode);
    }

    private sealed class OneConsoleClient : IConsoleDiscoveryClient
    {
        public Task DiscoverAsync(TimeSpan duration, Func<DiscoveredConsole, Task> onFound, CancellationToken cancellationToken) =>
            onFound(new DiscoveredConsole("192.168.1.40", "1A2B3C4D5E6F", "PS5-123", "PS5", ConsolePowerState.Standby, null));
    }
}
