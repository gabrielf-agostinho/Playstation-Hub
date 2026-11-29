using System.Net;
using System.Net.Http.Json;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class AuthenticationTests
{
    [Fact]
    public async Task Health_is_public()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient(HubTestHost.LanAddress);

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/settings/preferences")]
    [InlineData("/api/settings/host")]
    [InlineData("/api/system/status")]
    public async Task Protected_endpoints_require_a_session(string path)
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Setup_is_offered_only_to_the_local_machine()
    {
        await using var host = await HubTestHost.StartAsync();
        using var local = host.CreateClient();
        using var remote = host.CreateClient(HubTestHost.LanAddress);

        var localSession = await local.Http.GetFromJsonAsync<SessionResponse>("/api/auth/session", TestContext.Current.CancellationToken);
        var remoteSession = await remote.Http.GetFromJsonAsync<SessionResponse>("/api/auth/session", TestContext.Current.CancellationToken);
        var remoteSetup = await remote.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        Assert.True(localSession!.SetupRequired);
        Assert.True(localSession.SetupAllowed);
        Assert.False(remoteSession!.SetupAllowed);
        Assert.Equal(HttpStatusCode.Forbidden, remoteSetup.StatusCode);
    }

    [Fact]
    public async Task Setup_signs_in_and_cannot_be_repeated()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        var setup = await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        var again = await client.PostJsonAsync("/api/auth/setup", new { password = "another-password" });
        var session = await client.Http.GetFromJsonAsync<SessionResponse>("/api/auth/session", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, setup.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.True(session!.Authenticated);
        Assert.Equal("password", session.Method);
        Assert.False(session.SetupRequired);
    }

    [Fact]
    public async Task Setup_rejects_weak_password()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        var response = await client.PostJsonAsync("/api/auth/setup", new { password = "123" });
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem!.Errors!.ContainsKey("password"));
    }

    [Fact]
    public async Task Remote_devices_sign_in_with_the_administrator_password()
    {
        await using var host = await HubTestHost.StartAsync();
        using var local = host.CreateClient();
        using var remote = host.CreateClient(HubTestHost.LanAddress);
        await local.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        var wrong = await remote.PostJsonAsync("/api/auth/login", new { password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.False(remote.HasSessionCookie);

        var right = await remote.PostJsonAsync("/api/auth/login", new { password = TestData.Password });
        Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await remote.GetAsync("/api/system/status")).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_ends_other_sessions()
    {
        await using var host = await HubTestHost.StartAsync();
        using var first = host.CreateClient();
        using var second = host.CreateClient(HubTestHost.LanAddress);
        await first.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        await second.PostJsonAsync("/api/auth/login", new { password = TestData.Password });

        var change = await first.PostJsonAsync("/api/auth/password", new { currentPassword = TestData.Password, newPassword = "brand-new-password" });

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/system/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/system/status")).StatusCode);
    }

    [Fact]
    public async Task Change_password_requires_the_current_one()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        var response = await client.PostJsonAsync("/api/auth/password", new { currentPassword = "not-the-password", newPassword = "brand-new-password" });
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem!.Errors!.ContainsKey("currentPassword"));
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        await client.PostJsonAsync("/api/auth/logout", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/system/status")).StatusCode);
    }

    [Fact]
    public async Task Loopback_address_with_foreign_host_name_is_not_trusted()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/setup")
        {
            Content = JsonContent.Create(new { password = TestData.Password }),
        };
        request.Headers.Host = "attacker.example";

        var response = await client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
