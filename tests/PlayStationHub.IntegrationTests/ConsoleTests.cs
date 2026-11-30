using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR.Client;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class ConsoleTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Console_can_be_registered_edited_and_removed()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);

        var created = await client.PostJsonAsync("/api/consoles", TestData.Console(macAddress: "00-1a-2b-3c-4d-5e", hostId: "1a2b3c4d5e6f"));
        var console = await created.Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"/api/consoles/{console!.Id}", created.Headers.Location!.OriginalString);
        Assert.Equal("00:1A:2B:3C:4D:5E", console.MacAddress);
        Assert.Equal("1A2B3C4D5E6F", console.HostId);

        var updated = await client.PutJsonAsync($"/api/consoles/{console.Id}", TestData.Console("PS5 do quarto", "192.168.1.21"));
        var afterUpdate = await updated.Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("PS5 do quarto", afterUpdate!.Name);
        Assert.Null(afterUpdate.MacAddress);

        var list = await client.Http.GetFromJsonAsync<ConsoleResponse[]>("/api/consoles", TestContext.Current.CancellationToken);
        Assert.Equal("192.168.1.21", Assert.Single(list!).IpAddress);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/consoles/{console.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/consoles/{console.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/consoles/{console.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("", "192.168.1.20", null, "name")]
    [InlineData("PS5", "192.168.1", null, "ipAddress")]
    [InlineData("PS5", "fe80::1", null, "ipAddress")]
    [InlineData("PS5", "127.0.0.1", null, "ipAddress")]
    [InlineData("PS5", "192.168.1.20", "00:11:22:33:44", "macAddress")]
    public async Task Invalid_console_returns_field_error(string name, string ipAddress, string? macAddress, string field)
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);

        var response = await client.PostJsonAsync("/api/consoles", TestData.Console(name, ipAddress, macAddress));
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem!.Errors!.ContainsKey(field), $"Expected an error for {field}.");
    }

    [Fact]
    public async Task Duplicate_address_or_host_id_is_rejected()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        await client.PostJsonAsync("/api/consoles", TestData.Console(hostId: "1A2B3C4D5E6F"));

        var sameIp = await client.PostJsonAsync("/api/consoles", TestData.Console("Outro"));
        var sameHostId = await client.PostJsonAsync("/api/consoles", TestData.Console("Outro", "192.168.1.30", hostId: "1a2b3c4d5e6f"));

        Assert.True((await sameIp.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("ipAddress"));
        Assert.True((await sameHostId.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("hostId"));
    }

    [Fact]
    public async Task Changes_are_broadcast_to_connected_clients()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        await using var connection = client.CreateEventsConnection();
        var added = new TaskCompletionSource<ConsoleResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var updated = new TaskCompletionSource<ConsoleResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var removed = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<ConsoleResponse>("ConsoleAdded", added.SetResult);
        connection.On<ConsoleResponse>("ConsoleUpdated", updated.SetResult);
        connection.On<Guid>("ConsoleRemoved", removed.SetResult);
        await connection.StartAsync(TestContext.Current.CancellationToken);

        var created = await (await client.PostJsonAsync("/api/consoles", TestData.Console())).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);
        await client.PutJsonAsync($"/api/consoles/{created!.Id}", TestData.Console("Renomeado"));
        await client.DeleteAsync($"/api/consoles/{created.Id}");

        Assert.Equal(created.Id, (await added.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken)).Id);
        Assert.Equal("Renomeado", (await updated.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken)).Name);
        Assert.Equal(created.Id, await removed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Console_endpoints_require_a_session()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/consoles")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostJsonAsync("/api/consoles", TestData.Console())).StatusCode);
    }

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        return client;
    }
}
