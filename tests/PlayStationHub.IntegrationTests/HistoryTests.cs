using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class HistoryTests
{
    [Fact]
    public async Task Checks_and_transitions_are_recorded_and_listed_newest_first()
    {
        var probe = new FakeConsoleProbe(new ProbeResult(ConsolePowerState.Standby, null, null));
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IConsoleProbe>(probe));
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        var console = await (await client.PostJsonAsync("/api/consoles", TestData.Console())).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);

        await client.PostJsonAsync($"/api/consoles/{console!.Id}/check", new { });
        await client.PostJsonAsync($"/api/consoles/{console.Id}/check", new { });
        probe.Result = new ProbeResult(null, null, AnsweredPing: false);
        await client.PostJsonAsync($"/api/consoles/{console.Id}/check", new { });

        var changes = await GetAsync(client, "/api/consoles/history");
        var everything = await GetAsync(client, "/api/consoles/history?includeChecks=true");
        var firstPage = await GetAsync(client, "/api/consoles/history?includeChecks=true&pageSize=2");

        var items = changes.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, changes.GetProperty("total").GetInt32());
        Assert.Equal("offline", items[0].GetProperty("state").GetString());
        Assert.Equal("standby", items[0].GetProperty("previousState").GetString());
        Assert.Equal("standby", items[1].GetProperty("state").GetString());
        Assert.Equal("unknown", items[1].GetProperty("previousState").GetString());
        Assert.Equal("PS5 da sala", items[0].GetProperty("consoleName").GetString());
        Assert.Equal(5, everything.GetProperty("total").GetInt32());
        Assert.Equal(2, firstPage.GetProperty("items").GetArrayLength());
        Assert.Equal(5, firstPage.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Period_and_paging_are_validated_and_applied()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        var console = await (await client.PostJsonAsync("/api/consoles", TestData.Console())).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);
        await client.PostJsonAsync($"/api/consoles/{console!.Id}/check", new { });

        var future = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"));
        var past = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-1).ToString("O"));
        var none = await GetAsync(client, $"/api/consoles/history?includeChecks=true&from={future}");
        var some = await GetAsync(client, $"/api/consoles/history?includeChecks=true&from={past}&consoleId={console.Id}");
        var reversed = await client.GetAsync($"/api/consoles/history?from={future}&to={past}");
        var hugePage = await client.GetAsync("/api/consoles/history?pageSize=1000");

        Assert.Equal(0, none.GetProperty("total").GetInt32());
        Assert.Equal(1, some.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, hugePage.StatusCode);
    }

    [Fact]
    public async Task Removing_a_console_removes_its_history()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        var console = await (await client.PostJsonAsync("/api/consoles", TestData.Console())).Content.ReadFromJsonAsync<ConsoleResponse>(TestContext.Current.CancellationToken);
        await client.PostJsonAsync($"/api/consoles/{console!.Id}/check", new { });

        await client.DeleteAsync($"/api/consoles/{console.Id}");

        Assert.Equal(0, (await GetAsync(client, "/api/consoles/history?includeChecks=true")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Retention_is_part_of_monitoring_settings()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });

        var saved = await client.PutJsonAsync("/api/settings/monitoring", new { enabled = true, intervalSeconds = 60, historyRetentionDays = 7 });
        var kept = await client.PutJsonAsync("/api/settings/monitoring", new { enabled = false, intervalSeconds = 60 });
        var invalid = await client.PutJsonAsync("/api/settings/monitoring", new { enabled = true, intervalSeconds = 60, historyRetentionDays = 0 });

        Assert.Equal(7, (await saved.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("historyRetentionDays").GetInt32());
        Assert.Equal(7, (await kept.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("historyRetentionDays").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    private static async Task<JsonElement> GetAsync(HubClient client, string path) =>
        await client.Http.GetFromJsonAsync<JsonElement>(path, TestContext.Current.CancellationToken);
}
