using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Trophies;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class TrophySyncTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly DateTimeOffset Updated = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private static PsnTrophyTitle Title(string id, string name, int progress, DateTimeOffset updated) =>
        new(id, "trophy2", name, "PS5", null, progress, [2, 1, 0, 0], progress == 100 ? [2, 1, 0, 0] : [1, 0, 0, 0], updated);

    private static PsnTrophy Trophy(int id, string type, bool earned, bool hidden = false, string name = "Troféu") =>
        new(id, "default", type, $"{name} {id}", "Descrição", "https://psnobj.prod.dl.playstation.net/icon.png", hidden, earned, earned ? Updated.AddHours(id) : null, earned ? 12.5 : null);

    [Fact]
    public async Task Trophies_are_synchronized_incrementally_and_new_ones_announced()
    {
        var psn = new FakePsnClient();
        var announced = new List<TrophyEarned>();
        await using var host = await HubTestHost.StartAsync(services: s =>
        {
            s.AddSingleton<IPsnClient>(psn);
            s.AddScoped<IDomainEventSubscriber<TrophyEarned>>(_ => new Recorder(announced));
        });
        using var client = await ConnectedClientAsync(host);

        psn.TrophyTitles.AddRange([Title("NPWR00001_00", "Astro Bot", 33, Updated), Title("NPWR00002_00", "Gran Turismo 7", 100, Updated.AddDays(-5))]);
        psn.Trophies["NPWR00001_00"] = [Trophy(0, "bronze", earned: true), Trophy(1, "bronze", earned: false), Trophy(2, "silver", earned: false, hidden: true, name: "Segredo")];
        psn.Trophies["NPWR00002_00"] = [Trophy(0, "bronze", earned: true), Trophy(1, "bronze", earned: true), Trophy(2, "silver", earned: true)];

        Assert.Equal("completed", (await SyncAsync(client)).GetProperty("status").GetString());
        Assert.Empty(announced);

        var summary = await client.Http.GetFromJsonAsync<JsonElement>("/api/trophies/summary", TestContext.Current.CancellationToken);
        Assert.Equal(2, summary.GetProperty("titles").GetInt32());
        Assert.Equal(1, summary.GetProperty("completedTitles").GetInt32());
        Assert.Equal(3, summary.GetProperty("earned").GetProperty("bronze").GetInt32());
        Assert.Equal(1, summary.GetProperty("earned").GetProperty("silver").GetInt32());
        Assert.Equal(431, summary.GetProperty("level").GetInt32());

        var titles = await client.Http.GetFromJsonAsync<JsonElement>("/api/trophies/titles", TestContext.Current.CancellationToken);
        var astroId = titles.GetProperty("items")[0].GetProperty("id").GetGuid();
        var astro = await client.Http.GetFromJsonAsync<JsonElement>($"/api/trophies/titles/{astroId}", TestContext.Current.CancellationToken);
        var hidden = astro.GetProperty("trophies").EnumerateArray().Single(t => t.GetProperty("hidden").GetBoolean());
        Assert.Equal(JsonValueKind.Null, hidden.GetProperty("name").ValueKind);
        Assert.False(hidden.GetProperty("hasIcon").GetBoolean());

        // Second sync: only the title whose list changed is read again; its new trophy is announced.
        psn.TrophyTitles[0] = Title("NPWR00001_00", "Astro Bot", 66, Updated.AddDays(1));
        psn.Trophies["NPWR00001_00"][2] = Trophy(2, "silver", earned: true, hidden: true, name: "Segredo") with { EarnedAt = Updated.AddDays(2) };
        await SyncAsync(client);

        Assert.Equal(2, psn.TrophyReads["NPWR00001_00"]);
        Assert.Equal(1, psn.TrophyReads["NPWR00002_00"]);
        var earned = Assert.Single(announced);
        Assert.Equal("Segredo 2", earned.TrophyName);
        Assert.Equal(TrophyType.Silver, earned.Type);

        var recent = await client.Http.GetFromJsonAsync<JsonElement>("/api/trophies/earned", TestContext.Current.CancellationToken);
        Assert.Equal(5, recent.GetProperty("total").GetInt32());
        Assert.Equal("Segredo 2", recent.GetProperty("items")[0].GetProperty("trophy").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Running_out_of_requests_pauses_and_keeps_what_was_synchronized()
    {
        var psn = new FakePsnClient { RateLimitOn = "NPWR00002_00" };
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IPsnClient>(psn));
        using var client = await ConnectedClientAsync(host);
        psn.TrophyTitles.AddRange([Title("NPWR00001_00", "Astro Bot", 33, Updated), Title("NPWR00002_00", "Gran Turismo 7", 100, Updated)]);
        psn.Trophies["NPWR00001_00"] = [Trophy(0, "bronze", earned: true)];

        var result = await SyncAsync(client);

        Assert.Equal("paused", result.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, result.GetProperty("retryAt").ValueKind);
        var summary = await client.Http.GetFromJsonAsync<JsonElement>("/api/trophies/summary", TestContext.Current.CancellationToken);
        Assert.Equal(1, summary.GetProperty("earned").GetProperty("bronze").GetInt32());
    }

    private sealed class Recorder(List<TrophyEarned> events) : IDomainEventSubscriber<TrophyEarned>
    {
        public Task HandleAsync(TrophyEarned domainEvent, CancellationToken cancellationToken)
        {
            lock (events)
            {
                events.Add(domainEvent);
            }

            return Task.CompletedTask;
        }
    }

    private static async Task<JsonElement> SyncAsync(HubClient client)
    {
        await client.PostJsonAsync("/api/psn/sync", new { });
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
