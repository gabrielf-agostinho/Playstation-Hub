using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class PairingTests
{
    [Fact]
    public async Task Pairing_is_imported_from_chiaki_without_exposing_or_storing_plain_keys()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        var console = await RegisterAsync(client, hostId: "1A2B3C4D5E6F");

        var hostsResponse = await client.PostJsonAsync("/api/consoles/pairing/chiaki/hosts", new { content = TestData.ChiakiConfig });
        var hostsJson = await hostsResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var listed = JsonDocument.Parse(hostsJson).RootElement.GetProperty("hosts")[0];

        Assert.Equal(HttpStatusCode.OK, hostsResponse.StatusCode);
        Assert.Equal("1A:2B:3C:4D:5E:6F", listed.GetProperty("macAddress").GetString());
        Assert.True(listed.GetProperty("canWake").GetBoolean());
        Assert.Equal(console.GetProperty("id").GetGuid(), listed.GetProperty("matchedConsoleId").GetGuid());
        Assert.DoesNotContain("a1b2c3d4", hostsJson, StringComparison.OrdinalIgnoreCase);

        var imported = await client.PostJsonAsync($"/api/consoles/{console.GetProperty("id").GetGuid()}/pairing/chiaki", new { macAddress = "1A:2B:3C:4D:5E:6F", content = TestData.ChiakiConfig });
        var importedJson = await imported.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
        Assert.Equal("chiakiNg", JsonDocument.Parse(importedJson).RootElement.GetProperty("pairing").GetProperty("source").GetString());
        Assert.DoesNotContain("a1b2c3d4", importedJson, StringComparison.OrdinalIgnoreCase);

        // With WAL, recent writes live in the -wal file; every database file must be free of the plain key.
        var databaseFiles = Directory.GetFiles(Path.Combine(host.Root, "data"), "playstation-hub.db*");
        Assert.Contains(databaseFiles, f => f.EndsWith("-wal", StringComparison.Ordinal) || f.EndsWith(".db", StringComparison.Ordinal));
        foreach (var file in databaseFiles)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.Latin1);
            Assert.DoesNotContain("a1b2c3d4", await reader.ReadToEndAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
        }

        var removed = await client.DeleteAsync($"/api/consoles/{console.GetProperty("id").GetGuid()}/pairing");
        var afterRemoval = await removed.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, afterRemoval.GetProperty("pairing").ValueKind);
    }

    [Fact]
    public async Task Pairing_of_another_console_or_bad_content_is_rejected()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        var other = await RegisterAsync(client, hostId: "FFFFFFFFFFFF");
        var id = other.GetProperty("id").GetGuid();

        var wrongConsole = await client.PostJsonAsync($"/api/consoles/{id}/pairing/chiaki", new { macAddress = "1A:2B:3C:4D:5E:6F", content = TestData.ChiakiConfig });
        var unknownMac = await client.PostJsonAsync($"/api/consoles/{id}/pairing/chiaki", new { macAddress = "02:00:00:00:00:01", content = TestData.ChiakiConfig });
        var garbage = await client.PostJsonAsync("/api/consoles/pairing/chiaki/hosts", new { content = "garbage" });

        Assert.Equal(HttpStatusCode.BadRequest, wrongConsole.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownMac.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, garbage.StatusCode);
        Assert.True((await garbage.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("content"));
    }

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        return client;
    }

    private static async Task<JsonElement> RegisterAsync(HubClient client, string hostId) =>
        await (await client.PostJsonAsync("/api/consoles", TestData.Console(hostId: hostId))).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}
