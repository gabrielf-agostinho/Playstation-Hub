using System.Net;
using System.Net.Http.Json;
using PlayStationHub.Api.Hosting;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class DesktopModeTests
{
    private const string Token = "0123456789abcdef0123456789abcdef-desktop";

    [Fact]
    public async Task Desktop_token_opens_a_local_session_without_password()
    {
        await using var host = await HubTestHost.StartAsync(desktop: DesktopSession.CreateForTesting(Token));
        using var client = host.CreateClient();

        var signIn = await client.GetAsync($"/api/auth/desktop?token={Token}");
        var session = await client.Http.GetFromJsonAsync<SessionResponse>("/api/auth/session", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.True(session!.Authenticated);
        Assert.Equal("desktop", session.Method);
        Assert.True(session.DesktopMode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/system/status")).StatusCode);
    }

    [Fact]
    public async Task Desktop_sign_in_rejects_wrong_token_and_remote_callers()
    {
        await using var host = await HubTestHost.StartAsync(desktop: DesktopSession.CreateForTesting(Token));
        using var local = host.CreateClient();
        using var remote = host.CreateClient(HubTestHost.LanAddress);

        Assert.Equal(HttpStatusCode.Forbidden, (await local.GetAsync("/api/auth/desktop?token=wrong-token-wrong-token-wrong-token")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await remote.GetAsync($"/api/auth/desktop?token={Token}")).StatusCode);
    }

    [Fact]
    public async Task Desktop_sign_in_is_unavailable_in_standalone_mode()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/auth/desktop?token={Token}")).StatusCode);
    }

    [Fact]
    public async Task Desktop_session_does_not_survive_a_backend_restart()
    {
        var root = Directory.CreateTempSubdirectory("pshub-it-").FullName;
        try
        {
            string cookie;
            await using (var first = await HubTestHost.StartAsync(root, DesktopSession.CreateForTesting(Token)))
            {
                using var client = first.CreateClient();
                var response = await client.GetAsync($"/api/auth/desktop?token={Token}");
                cookie = response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
            }

            await using var second = await HubTestHost.StartAsync(root, DesktopSession.CreateForTesting(Token));
            using var replay = second.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/system/status");
            request.Headers.Add("Cookie", cookie);

            var replayed = await replay.Http.SendAsync(request, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, replayed.StatusCode);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Shutdown_requires_the_desktop_token()
    {
        await using var host = await HubTestHost.StartAsync(desktop: DesktopSession.CreateForTesting(Token));
        using var client = host.CreateClient();
        var stopping = false;
        host.App.Lifetime.ApplicationStopping.Register(() => stopping = true);

        var rejected = await client.PostJsonAsync("/api/system/shutdown", new { });
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        Assert.False(stopping);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/system/shutdown");
        request.Headers.Add(DesktopSession.TokenHeader, Token);
        var accepted = await client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.True(stopping);
    }
}
