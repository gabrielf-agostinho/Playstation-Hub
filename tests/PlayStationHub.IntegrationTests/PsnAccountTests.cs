using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class PsnAccountTests
{
    [Fact]
    public async Task Account_is_connected_with_an_npsso_and_its_refresh_token_kept_encrypted()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);

        var before = await client.Http.GetFromJsonAsync<JsonElement>("/api/psn/account", TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("account").ValueKind);
        Assert.Equal("encryptedFile", before.GetProperty("secretStorageKind").GetString());

        var connected = await client.PostJsonAsync("/api/psn/account", new { npsso = FakePsnClient.ValidNpsso, acceptRisks = true });
        var account = await connected.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, connected.StatusCode);
        Assert.Equal("Jogador_123", account.GetProperty("onlineId").GetString());
        Assert.Equal(431, account.GetProperty("trophyLevel").GetInt32());
        Assert.Equal(12, account.GetProperty("earnedTrophies").GetProperty("platinum").GetInt32());
        Assert.Equal("connected", account.GetProperty("status").GetString());

        var secrets = await File.ReadAllTextAsync(Path.Combine(host.Root, "data", "secrets.json"), TestContext.Current.CancellationToken);
        Assert.Contains("psn.refresh-token", secrets, StringComparison.Ordinal);
        Assert.DoesNotContain("refresh-1", secrets, StringComparison.Ordinal);
        Assert.DoesNotContain(FakePsnClient.ValidNpsso, secrets, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/psn/account")).StatusCode);
        var after = await client.Http.GetFromJsonAsync<JsonElement>("/api/psn/account", TestContext.Current.CancellationToken);
        Assert.Equal(JsonValueKind.Null, after.GetProperty("account").ValueKind);
        Assert.DoesNotContain("psn.refresh-token", await File.ReadAllTextAsync(Path.Combine(host.Root, "data", "secrets.json"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Connecting_requires_accepting_the_risks_and_a_valid_npsso()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);

        var withoutConsent = await client.PostJsonAsync("/api/psn/account", new { npsso = FakePsnClient.ValidNpsso, acceptRisks = false });
        var malformed = await client.PostJsonAsync("/api/psn/account", new { npsso = "abc", acceptRisks = true });
        var refused = await client.PostJsonAsync("/api/psn/account", new { npsso = new string('z', 64), acceptRisks = true });

        Assert.True((await withoutConsent.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("acceptRisks"));
        Assert.True((await malformed.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("npsso"));
        Assert.True((await refused.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("npsso"));
    }

    [Fact]
    public async Task Expired_session_marks_the_account_for_reconnection_and_keeps_the_hub_working()
    {
        var psn = new FakePsnClient();
        await using var host = await HubTestHost.StartAsync(services: s => s.AddSingleton<IPsnClient>(psn));
        using var client = await SignedInClientAsync(host);
        await client.PostJsonAsync("/api/psn/account", new { npsso = FakePsnClient.ValidNpsso, acceptRisks = true });

        psn.SessionRevoked = true;
        var refresh = await client.PostJsonAsync("/api/psn/account/refresh", new { });
        var status = await client.Http.GetFromJsonAsync<JsonElement>("/api/psn/account", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, refresh.StatusCode);
        Assert.Equal("reconnectRequired", status.GetProperty("account").GetProperty("status").GetString());
        Assert.Equal("Jogador_123", status.GetProperty("account").GetProperty("onlineId").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/consoles")).StatusCode);
    }

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        return client;
    }
}
