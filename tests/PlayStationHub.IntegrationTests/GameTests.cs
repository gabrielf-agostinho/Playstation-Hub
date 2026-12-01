using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using PlayStationHub.IntegrationTests.Infrastructure;

namespace PlayStationHub.IntegrationTests;

public sealed class GameTests
{
    /// <summary>A valid 1×1 PNG.</summary>
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    [Fact]
    public async Task Library_supports_search_filters_and_sorting()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        await AddAsync(client, "Pokémon Legends", "ps5", "RPG");
        await AddAsync(client, "Astro Bot", "ps5", "Plataforma");
        await AddAsync(client, "Bloodborne", "ps4", "RPG");

        var byAccentlessSearch = await ListAsync(client, "?search=pokemon");
        var ps4 = await ListAsync(client, "?platform=ps4");
        var rpg = await ListAsync(client, "?category=RPG");
        var recent = await ListAsync(client, "?sort=recentlyAdded");
        var all = await ListAsync(client, "");

        Assert.Equal(["Pokémon Legends"], Titles(byAccentlessSearch));
        Assert.Equal(["Bloodborne"], Titles(ps4));
        Assert.Equal(["Bloodborne", "Pokémon Legends"], Titles(rpg));
        Assert.Equal("Bloodborne", Titles(recent)[0]);
        Assert.Equal(["Astro Bot", "Bloodborne", "Pokémon Legends"], Titles(all));
        Assert.Equal(["Plataforma", "RPG"], all.GetProperty("categories").EnumerateArray().Select(c => c.GetString()).ToList());
    }

    [Fact]
    public async Task Game_can_be_edited_given_a_cover_and_removed()
    {
        await using var host = await HubTestHost.StartAsync();
        using var client = await SignedInClientAsync(host);
        var id = (await AddAsync(client, "Astro Bot", "ps5", null, "PPSA01325_00")).GetProperty("id").GetGuid();

        var duplicate = await client.PostJsonAsync("/api/games", new { title = "Outro", titleId = "PPSA01325", platform = "ps5" });
        Assert.True((await duplicate.Content.ReadFromJsonAsync<ValidationProblem>(TestContext.Current.CancellationToken))!.Errors!.ContainsKey("titleId"));

        var edited = await client.PutJsonAsync($"/api/games/{id}", new { title = "Astro Bot (2024)", titleId = "PPSA01325_00", platform = "ps5", category = "Plataforma" });
        Assert.Equal("Astro Bot (2024)", (await edited.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("title").GetString());

        var cover = await UploadAsync(client, id, Png, "image/png");
        var coverId = (await cover.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("coverImageId").GetString();
        var image = await client.GetAsync($"/api/images/{coverId}");
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await image.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));

        // A script disguised as an image is refused, whatever type the client declares.
        var disguised = await UploadAsync(client, id, "<svg onload=alert(1)>"u8.ToArray(), "image/png");
        Assert.Equal(HttpStatusCode.BadRequest, disguised.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/games/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/games/{id}")).StatusCode);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HubClient client, Guid id, byte[] bytes, string contentType)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", "capa.png");
        return await client.Http.PutAsync($"/api/games/{id}/cover", form, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> AddAsync(HubClient client, string title, string platform, string? category, string? titleId = null)
    {
        var response = await client.PostJsonAsync("/api/games", new { title, titleId, platform, category });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ListAsync(HubClient client, string query) =>
        await client.Http.GetFromJsonAsync<JsonElement>($"/api/games{query}", TestContext.Current.CancellationToken);

    private static List<string?> Titles(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(g => g.GetProperty("title").GetString())];

    private static async Task<HubClient> SignedInClientAsync(HubTestHost host)
    {
        var client = host.CreateClient();
        await client.PostJsonAsync("/api/auth/setup", new { password = TestData.Password });
        return client;
    }
}
