using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class PsnSyncTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static PsnPlayedGame Played(string titleId, string name, double hours, string category = "ps5_native_game") =>
        new(titleId, name, null, category, 5, DateTimeOffset.UtcNow.AddDays(-30), DateTimeOffset.UtcNow.AddHours(-2), TimeSpan.FromHours(hours));

    [Fact]
    public async Task Library_is_merged_with_manual_entries_and_play_time_becomes_history()
    {
        var psn = new FakePsnClient();
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IPsnClient>(psn));
        using var client = await ConnectedClientAsync(host);

        await client.PostJsonAsync("/api/games", new { title = "Meu Astro Bot", titleId = "PPSA01325_00", platform = "ps5", category = "Favoritos" });
        await client.PostJsonAsync("/api/games", new { title = "Bloodborne", platform = "ps4" });
        psn.PlayedGames.AddRange(
        [
            Played("PPSA01325_00", "ASTRO BOT", 10),
            Played("CUSA00207_00", "Bloodborne", 120, "ps4_game"),
            Played("PPSA04609_00", "Gran Turismo 7", 3),
            Played("XX-INVALID", "Jogo estranho", 1),
        ]);

        var first = await SyncAsync(client);
        Assert.Equal("partial", first.GetProperty("status").GetString());
        Assert.Contains(first.GetProperty("problems").EnumerateArray(), p => p.GetString()!.Contains("Jogo estranho", StringComparison.Ordinal));

        var games = await client.Http.GetFromJsonAsync<JsonElement>("/api/games?pageSize=50", TestContext.Current.CancellationToken);
        var byTitle = games.GetProperty("items").EnumerateArray().ToDictionary(g => g.GetProperty("title").GetString()!);
        Assert.Equal(3, byTitle.Count);
        Assert.Equal("manual", byTitle["Meu Astro Bot"].GetProperty("source").GetString());
        Assert.Equal("Favoritos", byTitle["Meu Astro Bot"].GetProperty("category").GetString());
        Assert.Equal(36000, byTitle["Meu Astro Bot"].GetProperty("psnPlayTimeSeconds").GetDouble());
        Assert.Equal("CUSA00207_00", byTitle["Bloodborne"].GetProperty("titleId").GetString());
        Assert.Equal("psn", byTitle["Gran Turismo 7"].GetProperty("source").GetString());

        psn.PlayedGames[0] = Played("PPSA01325_00", "ASTRO BOT", 12);
        Assert.Equal("partial", (await SyncAsync(client)).GetProperty("status").GetString());

        var astroId = byTitle["Meu Astro Bot"].GetProperty("id").GetGuid();
        var sessions = await client.Http.GetFromJsonAsync<JsonElement>($"/api/games/{astroId}/sessions", TestContext.Current.CancellationToken);
        var entry = Assert.Single(sessions.GetProperty("items").EnumerateArray());
        Assert.Equal("psn", entry.GetProperty("source").GetString());
        Assert.Equal(7200, entry.GetProperty("durationSeconds").GetDouble());

        var account = await client.Http.GetFromJsonAsync<JsonElement>("/api/psn/account", TestContext.Current.CancellationToken);
        Assert.NotEqual(JsonValueKind.Null, account.GetProperty("account").GetProperty("lastLibrarySyncAt").ValueKind);
    }

    [Fact]
    public async Task Titles_running_on_the_console_become_play_sessions()
    {
        var probe = new FakeConsoleProbe(new ProbeResult(ConsolePowerState.On, "1A2B3C4D5E6F", null, "Astro Bot", "PPSA01325_00"));
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleProbe>(probe));
        using var client = await ConnectedClientAsync(host);
        var game = await (await client.PostJsonAsync("/api/games", new { title = "Astro Bot", titleId = "PPSA01325_00", platform = "ps5" })).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var console = await (await client.PostJsonAsync("/api/consoles", TestData.Console(hostId: "1A2B3C4D5E6F"))).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);

        await client.PostJsonAsync($"/api/consoles/{console!.Id}/check", new { });
        var open = await SessionsAsync(client, game.GetProperty("id").GetGuid());
        Assert.True(open[0].GetProperty("isOpen").GetBoolean());
        Assert.Equal("console", open[0].GetProperty("source").GetString());

        probe.Result = new ProbeResult(ConsolePowerState.On, "1A2B3C4D5E6F", null);
        await client.PostJsonAsync($"/api/consoles/{console.Id}/check", new { });
        var closed = await SessionsAsync(client, game.GetProperty("id").GetGuid());
        Assert.False(Assert.Single(closed).GetProperty("isOpen").GetBoolean());

        var library = await client.Http.GetFromJsonAsync<JsonElement>("/api/games?sort=recentlyPlayed", TestContext.Current.CancellationToken);
        Assert.NotEqual(JsonValueKind.Null, library.GetProperty("items")[0].GetProperty("lastPlayedAt").ValueKind);
    }

    [Fact]
    public async Task Play_sessions_can_be_entered_manually()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await ConnectedClientAsync(host);
        var id = (await (await client.PostJsonAsync("/api/games", new { title = "Astro Bot", platform = "ps5" })).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetGuid();

        var added = await client.PostJsonAsync($"/api/games/{id}/sessions", new { startedAt = DateTimeOffset.UtcNow.AddHours(-3), durationMinutes = 90 });
        var future = await client.PostJsonAsync($"/api/games/{id}/sessions", new { startedAt = DateTimeOffset.UtcNow.AddHours(3), durationMinutes = 90 });

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Equal("manual", (await SessionsAsync(client, id))[0].GetProperty("source").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
    }

    private static async Task<List<JsonElement>> SessionsAsync(HubClient client, Guid gameId) =>
        [.. (await client.Http.GetFromJsonAsync<JsonElement>($"/api/games/{gameId}/sessions", TestContext.Current.CancellationToken)).GetProperty("items").EnumerateArray()];

    private static async Task<JsonElement> SyncAsync(HubClient client)
    {
        var started = await client.PostJsonAsync("/api/psn/sync", new { });
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var deadline = DateTime.UtcNow + Timeout;
        while (true)
        {
            var current = await client.Http.GetFromJsonAsync<JsonElement>("/api/psn/sync", TestContext.Current.CancellationToken);
            if (current.GetProperty("status").GetString() is not ("running" or "idle"))
            {
                return current;
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The synchronization did not finish.");
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private static async Task<HubClient> ConnectedClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        await client.PostJsonAsync("/api/psn/account", new { npsso = FakePsnClient.ValidNpsso, acceptRisks = true });
        return client;
    }
}
