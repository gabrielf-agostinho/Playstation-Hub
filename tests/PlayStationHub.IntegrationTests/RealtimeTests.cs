using Microsoft.AspNetCore.SignalR.Client;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class RealtimeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Authenticated_client_receives_preference_changes_made_elsewhere()
    {
        await using var host = await HubTestHost.StartAsync();
        using var listener = host.CreateClient();
        using var editor = host.CreateClient(HubTestHost.LanAddress);
        await listener.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        await editor.PostJsonAsync("/api/auth/login", new { password = TestData.Password });

        await using var connection = listener.CreateEventsConnection();
        var received = new TaskCompletionSource<PreferencesResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<PreferencesResponse>("PreferencesChanged", received.SetResult);
        await connection.StartAsync(TestContext.Current.CancellationToken);

        await editor.PutJsonAsync("/api/settings/preferences", TestData.Preferences("Atualizado remotamente"));

        var preferences = await received.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal("Atualizado remotamente", preferences.HubName);
        Assert.Equal("violet", preferences.AccentColor);
    }

    [Fact]
    public async Task Connected_client_count_is_broadcast()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        await using var connection = client.CreateEventsConnection();
        var count = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<int>("ConnectedClientsChanged", count.SetResult);
        await connection.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, await count.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Anonymous_clients_cannot_connect()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await using var connection = client.CreateEventsConnection();

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(TestContext.Current.CancellationToken));

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, exception.StatusCode);
    }
}
