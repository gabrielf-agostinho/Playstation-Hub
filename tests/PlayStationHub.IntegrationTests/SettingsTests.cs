using System.Net;
using System.Net.Http.Json;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class SettingsTests
{
    [Fact]
    public async Task Preferences_are_persisted_across_restarts()
    {
        var root = Directory.CreateTempSubdirectory("pshub-it-").FullName;
        try
        {
            await using (var first = await HubTestHost.StartAsync(root))
            {
                using var client = first.CreateClient();
                await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
                var update = await client.PutJsonAsync("/api/settings/preferences", TestData.Preferences("Sala de jogos"));
                Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            }

            await using var second = await HubTestHost.StartAsync(root);
            using var remote = second.CreateClient(HubTestHost.LanAddress);
            await remote.PostJsonAsync("/api/auth/login", new { password = TestData.Password });

            var preferences = await remote.Http.GetFromJsonAsync<PreferencesResponse>("/api/settings/preferences", TestContext.Current.CancellationToken);

            Assert.Equal("Sala de jogos", preferences!.HubName);
            Assert.Equal("violet", preferences.AccentColor);
            Assert.True(preferences.ReduceMotion);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Invalid_preferences_return_field_errors()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        var blank = await client.PutJsonAsync("/api/settings/preferences", TestData.Preferences(hubName: " "));
        var problem = await blank.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken);
        var unknownAccent = await client.PutJsonAsync("/api/settings/preferences", TestData.Preferences(accent: "neon"));

        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.True(problem!.Errors!.ContainsKey("hubName"));
        Assert.Equal(HttpStatusCode.BadRequest, unknownAccent.StatusCode);
    }

    [Fact]
    public async Task Host_settings_are_written_to_the_config_file_and_require_restart()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        var response = await client.PutJsonAsync("/api/settings/host", new { listenAddress = "0.0.0.0", port = 6123, useHttps = true });
        var settings = await response.Content.ReadFromJsonAsync<HostSettingsResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(settings!.IsLoopbackOnly);
        Assert.True(settings.RestartRequired);
        Assert.Equal("127.0.0.1", settings.ActiveListenAddress);
        Assert.Contains("6123", await File.ReadAllTextAsync(Path.Combine(host.Root, "config", "hub.json"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Network_access_cannot_be_enabled_without_an_administrator_password()
    {
        const string token = "0123456789abcdef0123456789abcdef-desktop";
        await using var host = await HubTestHost.StartAsync(desktop: PlayStationHub.Api.Hosting.DesktopSession.CreateForTesting(token));
        using var client = host.CreateClient();
        await client.GetAsync($"/api/auth/desktop?token={token}");

        var response = await client.PutJsonAsync("/api/settings/host", new { listenAddress = "0.0.0.0", port = 5280, useHttps = false });
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem!.Errors!.ContainsKey("listenAddress"));
        Assert.False(File.Exists(Path.Combine(host.Root, "config", "hub.json")));
    }

    [Fact]
    public async Task Unknown_api_routes_return_not_found_instead_of_the_web_app()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/does-not-exist")).StatusCode);
    }

    [Fact]
    public async Task System_status_reports_database_and_unimplemented_modules()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        var json = await client.Http.GetStringAsync("/api/system/status", TestContext.Current.CancellationToken);

        Assert.Contains("\"database\":\"healthy\"", json, StringComparison.Ordinal);
        Assert.Contains("\"key\":\"console\",\"name\":\"Console\",\"availability\":\"available\"", json, StringComparison.Ordinal);
        Assert.Contains("\"key\":\"remote-play\",\"name\":\"Remote Play\",\"availability\":\"available\"", json, StringComparison.Ordinal);
        Assert.Contains("\"key\":\"achievements\",\"name\":\"Achievements\",\"availability\":\"notImplemented\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }
}
