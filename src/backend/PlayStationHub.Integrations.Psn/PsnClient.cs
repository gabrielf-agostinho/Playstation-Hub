using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Xml;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Psn;

/// <summary>
/// Minimal client for the unofficial PSN endpoints documented in docs/psn-integration.md. Tokens and the NPSSO are
/// never logged.
/// </summary>
internal sealed partial class PsnClient(HttpClient http, PsnRateLimiter limiter, TimeProvider timeProvider, ILogger<PsnClient> logger) : IPsnClient
{
    internal const string AuthBaseUrl = "https://ca.account.sony.com/api/authz/v3/oauth";
    internal const string ApiBaseUrl = "https://m.np.playstation.com/api";

    // Public client registration of the official PlayStation mobile app, as used by the community libraries.
    private const string ClientId = "09515159-7237-4370-9b40-3806e67c0891";
    private const string ClientBasicCredential = "MDk1MTUxNTktNzIzNy00MzcwLTliNDAtMzgwNmU2N2MwODkxOnVjUGprYTV0bnRCMktxc1A=";
    private const string RedirectUri = "com.scee.psxandroid.scecompcall://redirect";
    private const string Scope = "psn:mobile.v2.core psn:clientapp";

    public async Task<PsnTokens> ExchangeNpssoAsync(string npsso, CancellationToken cancellationToken)
    {
        limiter.Acquire();
        var query = string.Join('&',
            "access_type=offline",
            $"client_id={ClientId}",
            $"redirect_uri={Uri.EscapeDataString(RedirectUri)}",
            "response_type=code",
            $"scope={Uri.EscapeDataString(Scope)}");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{AuthBaseUrl}/authorize?{query}");
        request.Headers.Add("Cookie", $"npsso={npsso}");

        using var response = await SendAsync(request, "authorize", cancellationToken).ConfigureAwait(false);

        // Success is a redirect to the app's custom scheme carrying the code; anything else means the NPSSO was refused.
        var location = response.Headers.Location?.ToString();
        var code = location is null ? null : QueryValue(location, "code");
        if (code is null)
        {
            if ((int)response.StatusCode >= 500)
            {
                throw new PsnUnavailableException($"A PSN respondeu {(int)response.StatusCode} ao validar o NPSSO.");
            }

            throw new PsnAuthenticationException("A PSN não aceitou o NPSSO.");
        }

        return await RequestTokensAsync(
            [
                new("code", code),
                new("redirect_uri", RedirectUri),
                new("grant_type", "authorization_code"),
                new("token_format", "jwt"),
            ],
            cancellationToken).ConfigureAwait(false);
    }

    public Task<PsnTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        limiter.Acquire();
        return RequestTokensAsync(
            [
                new("refresh_token", refreshToken),
                new("grant_type", "refresh_token"),
                new("token_format", "jwt"),
                new("scope", Scope),
            ],
            cancellationToken);
    }

    public async Task<PsnRemoteProfile> GetProfileAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var profile = await GetJsonAsync(accessToken, "userProfile/v1/internal/users/me/profiles", cancellationToken).ConfigureAwait(false);
        using var summary = await GetJsonAsync(accessToken, "trophy/v1/users/me/trophySummary", cancellationToken).ConfigureAwait(false);

        var root = profile.RootElement;
        var onlineId = root.TryGetProperty("onlineId", out var id) ? id.GetString() : null;
        if (string.IsNullOrWhiteSpace(onlineId))
        {
            throw new PsnUnavailableException("A PSN devolveu um perfil sem ID online.");
        }

        var trophies = summary.RootElement;
        var earned = trophies.TryGetProperty("earnedTrophies", out var counts) ? counts : default;
        return new PsnRemoteProfile(
            onlineId,
            LargestAvatar(root),
            root.TryGetProperty("isPlus", out var plus) && plus.ValueKind == JsonValueKind.True,
            Number(trophies, "trophyLevel"),
            Number(trophies, "progress"),
            Number(trophies, "tier"),
            Number(earned, "bronze"),
            Number(earned, "silver"),
            Number(earned, "gold"),
            Number(earned, "platinum"));
    }

    public async Task<PsnPage<PsnPlayedGame>> GetPlayedGamesAsync(string accessToken, int offset, int limit, CancellationToken cancellationToken)
    {
        var path = $"gamelist/v2/users/me/titles?categories=ps4_game,ps5_native_game,pspc_game&limit={limit}&offset={offset}";
        using var json = await GetJsonAsync(accessToken, path, cancellationToken).ConfigureAwait(false);
        var root = json.RootElement;
        var items = new List<PsnPlayedGame>();
        if (root.TryGetProperty("titles", out var titles) && titles.ValueKind == JsonValueKind.Array)
        {
            foreach (var title in titles.EnumerateArray())
            {
                var titleId = Text(title, "titleId");
                var name = Text(title, "localizedName") ?? Text(title, "name");
                if (titleId is null || name is null)
                {
                    continue;
                }

                items.Add(new PsnPlayedGame(
                    titleId,
                    name,
                    Url(Text(title, "localizedImageUrl") ?? Text(title, "imageUrl")),
                    Text(title, "category"),
                    Number(title, "playCount"),
                    Date(Text(title, "firstPlayedDateTime")),
                    Date(Text(title, "lastPlayedDateTime")),
                    Duration(Text(title, "playDuration"))));
            }
        }

        return new PsnPage<PsnPlayedGame>(items, Number(root, "totalItemCount") ?? items.Count, Number(root, "nextOffset"));
    }

    public async Task<PsnPage<PsnTrophyTitle>> GetTrophyTitlesAsync(string accessToken, int offset, int limit, CancellationToken cancellationToken)
    {
        using var json = await GetJsonAsync(accessToken, $"trophy/v1/users/me/trophyTitles?limit={limit}&offset={offset}", cancellationToken).ConfigureAwait(false);
        var root = json.RootElement;
        var items = new List<PsnTrophyTitle>();
        if (root.TryGetProperty("trophyTitles", out var titles) && titles.ValueKind == JsonValueKind.Array)
        {
            foreach (var title in titles.EnumerateArray())
            {
                var id = Text(title, "npCommunicationId");
                var name = Text(title, "trophyTitleName");
                var updated = Date(Text(title, "lastUpdatedDateTime"));
                if (id is null || name is null || updated is null)
                {
                    continue;
                }

                items.Add(new PsnTrophyTitle(
                    id,
                    Text(title, "npServiceName") ?? "trophy",
                    name,
                    Text(title, "trophyTitlePlatform"),
                    Url(Text(title, "trophyTitleIconUrl")),
                    Number(title, "progress") ?? 0,
                    Counts(title, "definedTrophies"),
                    Counts(title, "earnedTrophies"),
                    updated.Value));
            }
        }

        return new PsnPage<PsnTrophyTitle>(items, Number(root, "totalItemCount") ?? items.Count, Number(root, "nextOffset"));
    }

    public async Task<IReadOnlyList<PsnTrophy>> GetTrophiesAsync(string accessToken, string npCommunicationId, string npServiceName, CancellationToken cancellationToken)
    {
        var id = Uri.EscapeDataString(npCommunicationId);
        var service = Uri.EscapeDataString(npServiceName);
        using var definitions = await GetJsonAsync(accessToken, $"trophy/v1/npCommunicationIds/{id}/trophyGroups/all/trophies?npServiceName={service}", cancellationToken).ConfigureAwait(false);
        using var progress = await GetJsonAsync(accessToken, $"trophy/v1/users/me/npCommunicationIds/{id}/trophyGroups/all/trophies?npServiceName={service}", cancellationToken).ConfigureAwait(false);

        // The definition says what a trophy is; the user endpoint says whether it was earned. Joined on trophyId.
        var earned = Trophies(progress.RootElement).ToDictionary(t => Number(t, "trophyId") ?? -1);
        return [.. Trophies(definitions.RootElement)
            .Where(t => Number(t, "trophyId") is not null)
            .Select(t =>
            {
                var trophyId = Number(t, "trophyId")!.Value;
                earned.TryGetValue(trophyId, out var user);
                var isEarned = user.ValueKind == JsonValueKind.Object && user.TryGetProperty("earned", out var e) && e.ValueKind == JsonValueKind.True;
                return new PsnTrophy(
                    trophyId,
                    Text(t, "trophyGroupId"),
                    Text(t, "trophyType"),
                    Text(t, "trophyName"),
                    Text(t, "trophyDetail"),
                    Text(t, "trophyIconUrl"),
                    t.TryGetProperty("trophyHidden", out var hidden) && hidden.ValueKind == JsonValueKind.True,
                    isEarned,
                    isEarned ? Date(Text(user, "earnedDateTime")) : null,
                    double.TryParse(Text(user, "trophyEarnedRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) ? rate : null);
            })];
    }

    private static List<JsonElement> Trophies(JsonElement root) =>
        root.TryGetProperty("trophies", out var trophies) && trophies.ValueKind == JsonValueKind.Array ? [.. trophies.EnumerateArray()] : [];

    private static int[] Counts(JsonElement element, string property)
    {
        var counts = element.TryGetProperty(property, out var value) ? value : default;
        return [Number(counts, "bronze") ?? 0, Number(counts, "silver") ?? 0, Number(counts, "gold") ?? 0, Number(counts, "platinum") ?? 0];
    }

    internal static string? Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    internal static Uri? Url(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null;

    internal static DateTimeOffset? Date(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : null;

    /// <summary>The PSN writes play time as an ISO 8601 duration, e.g. PT228H56M33S.</summary>
    internal static TimeSpan? Duration(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return XmlConvert.ToTimeSpan(value);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>GET on the data API with the user's token; maps PSN failures to the hub's exceptions.</summary>
    internal async Task<JsonDocument> GetJsonAsync(string accessToken, string path, CancellationToken cancellationToken)
    {
        limiter.Acquire();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiBaseUrl}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await SendAsync(request, path, cancellationToken).ConfigureAwait(false);
        ThrowOnFailure(response, path);
        return await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PsnTokens> RequestTokensAsync(IEnumerable<KeyValuePair<string, string>> form, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{AuthBaseUrl}/token") { Content = new FormUrlEncodedContent(form) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", ClientBasicCredential);

        using var response = await SendAsync(request, "token", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new PsnAuthenticationException("A PSN recusou as credenciais.");
        }

        ThrowOnFailure(response, "token");
        using var json = await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false);
        var root = json.RootElement;
        var access = root.TryGetProperty("access_token", out var a) ? a.GetString() : null;
        var refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() : null;
        if (access is null || refresh is null)
        {
            throw new PsnUnavailableException("A PSN devolveu uma resposta de autenticação incompleta.");
        }

        var now = timeProvider.GetUtcNow();
        var expiresIn = Number(root, "expires_in") ?? 3600;
        var refreshExpiresIn = Number(root, "refresh_token_expires_in");
        return new PsnTokens(access, now.AddSeconds(expiresIn), refresh, refreshExpiresIn is { } seconds ? now.AddSeconds(seconds) : null);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string operation, CancellationToken cancellationToken)
    {
        try
        {
            var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            logger.LogDebug("PSN {Operation} answered {StatusCode}", operation, (int)response.StatusCode);
            return response;
        }
        catch (HttpRequestException exception)
        {
            throw new PsnUnavailableException("Não foi possível falar com a PSN. Verifique a conexão com a internet.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PsnUnavailableException("A PSN demorou demais para responder.", exception);
        }
    }

    private static void ThrowOnFailure(HttpResponseMessage response, string operation)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
            case HttpStatusCode.Forbidden:
                throw new PsnAuthenticationException("A PSN recusou o acesso.");
            case HttpStatusCode.TooManyRequests:
                throw new PsnRateLimitedException("A PSN pediu para reduzir o ritmo de requisições.")
                {
                    RetryAt = response.Headers.RetryAfter?.Date
                        ?? (response.Headers.RetryAfter?.Delta is { } delta ? DateTimeOffset.UtcNow + delta : null),
                };
            default:
                throw new PsnUnavailableException($"A PSN respondeu {(int)response.StatusCode} em {operation}.");
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException exception)
        {
            throw new PsnUnavailableException("A PSN devolveu uma resposta em formato inesperado.", exception);
        }
    }

    private static Uri? LargestAvatar(JsonElement profile)
    {
        if (!profile.TryGetProperty("avatars", out var avatars) || avatars.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string[] preference = ["xl", "l", "m", "s"];
        return avatars.EnumerateArray()
            .Select(a => (Size: a.TryGetProperty("size", out var s) ? s.GetString() : null, Url: a.TryGetProperty("url", out var u) ? u.GetString() : null))
            .Where(a => a.Url is not null && Uri.TryCreate(a.Url, UriKind.Absolute, out _))
            .OrderBy(a => Array.IndexOf(preference, a.Size) is var index and >= 0 ? index : preference.Length)
            .Select(a => new Uri(a.Url!))
            .FirstOrDefault();
    }

    /// <summary>Reads a number the PSN may send as a JSON number or as text.</summary>
    internal static int? Number(JsonElement element, string property)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(property, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
    }

    private static string? QueryValue(string url, string name)
    {
        var question = url.IndexOf('?', StringComparison.Ordinal);
        if (question < 0)
        {
            return null;
        }

        foreach (var pair in url[(question + 1)..].Split('&'))
        {
            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0 && pair[..equals] == name)
            {
                var value = Uri.UnescapeDataString(pair[(equals + 1)..]);
                return value.Length > 0 ? value : null;
            }
        }

        return null;
    }
}
