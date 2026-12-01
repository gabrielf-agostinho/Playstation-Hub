using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Psn;
using PlayStationHub.Integrations.Psn;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class PsnClientTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Npsso = new('a', 64);

    [Fact]
    public async Task Npsso_is_exchanged_for_tokens_without_following_the_redirect()
    {
        var handler = new ScriptedHandler(
            request => Redirect("com.scee.psxandroid.scecompcall://redirect/?code=v3.ABC123&cid=x"),
            request => Json("""{"access_token":"access","expires_in":3599,"refresh_token":"refresh","refresh_token_expires_in":5183999,"token_type":"bearer"}"""));

        var tokens = await Client(handler).ExchangeNpssoAsync(Npsso, TestContext.Current.CancellationToken);

        Assert.Equal("access", tokens.AccessToken);
        Assert.Equal("refresh", tokens.RefreshToken);
        Assert.Equal(Now.AddSeconds(3599), tokens.AccessTokenExpiresAt);
        Assert.Equal(Now.AddSeconds(5183999), tokens.RefreshTokenExpiresAt);

        var authorize = handler.Requests[0];
        Assert.StartsWith("https://ca.account.sony.com/api/authz/v3/oauth/authorize?access_type=offline&client_id=09515159-7237-4370-9b40-3806e67c0891", authorize.Uri, StringComparison.Ordinal);
        Assert.Equal($"npsso={Npsso}", authorize.Cookie);
        var token = handler.Requests[1];
        Assert.Equal("Basic", token.Authorization?.Scheme);
        Assert.Contains("code=v3.ABC123", token.Body, StringComparison.Ordinal);
        Assert.Contains("grant_type=authorization_code", token.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refused_npsso_is_an_authentication_error()
    {
        var handler = new ScriptedHandler(_ => Redirect("com.scee.psxandroid.scecompcall://redirect/?error=login_required"));

        await Assert.ThrowsAsync<PsnAuthenticationException>(() => Client(handler).ExchangeNpssoAsync(Npsso, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Refresh_sends_the_scope_and_maps_refusal()
    {
        var handler = new ScriptedHandler(
            _ => Json("""{"access_token":"a2","expires_in":3600,"refresh_token":"r2"}"""),
            _ => new HttpResponseMessage(HttpStatusCode.BadRequest));
        var client = Client(handler);

        var tokens = await client.RefreshAsync("r1", TestContext.Current.CancellationToken);

        Assert.Equal("r2", tokens.RefreshToken);
        Assert.Null(tokens.RefreshTokenExpiresAt);
        Assert.Contains("grant_type=refresh_token", handler.Requests[0].Body, StringComparison.Ordinal);
        Assert.Contains("scope=psn%3Amobile.v2.core+psn%3Aclientapp", handler.Requests[0].Body, StringComparison.Ordinal);
        await Assert.ThrowsAsync<PsnAuthenticationException>(() => client.RefreshAsync("r2", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Profile_is_read_from_profile_and_trophy_summary()
    {
        var handler = new ScriptedHandler(
            _ => Json("""{"onlineId":"Jogador_123","isPlus":true,"avatars":[{"size":"s","url":"https://psn-rsc.prod.dl.playstation.net/s.png"},{"size":"xl","url":"https://psn-rsc.prod.dl.playstation.net/xl.png"}]}"""),
            _ => Json("""{"accountId":"123","trophyLevel":"431","progress":56,"tier":5,"earnedTrophies":{"bronze":900,"silver":250,"gold":80,"platinum":12}}"""));

        var profile = await Client(handler).GetProfileAsync("token", TestContext.Current.CancellationToken);

        Assert.Equal("Jogador_123", profile.OnlineId);
        Assert.True(profile.IsPlus);
        Assert.Equal("https://psn-rsc.prod.dl.playstation.net/xl.png", profile.AvatarUrl!.ToString());
        Assert.Equal(431, profile.TrophyLevel);
        Assert.Equal(56, profile.TrophyProgress);
        Assert.Equal(12, profile.Platinum);
        Assert.Equal("Bearer", handler.Requests[0].Authorization?.Scheme);
        Assert.Equal("https://m.np.playstation.com/api/userProfile/v1/internal/users/me/profiles", handler.Requests[0].Uri);
        Assert.Equal("https://m.np.playstation.com/api/trophy/v1/users/me/trophySummary", handler.Requests[1].Uri);
    }

    [Fact]
    public async Task Failures_are_mapped_to_the_hub_exceptions()
    {
        var retryAt = Now.AddMinutes(5);
        var tooMany = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        tooMany.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(retryAt);

        await Assert.ThrowsAsync<PsnAuthenticationException>(() => Client(new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))).GetProfileAsync("t", TestContext.Current.CancellationToken));
        var limited = await Assert.ThrowsAsync<PsnRateLimitedException>(() => Client(new ScriptedHandler(_ => tooMany)).GetProfileAsync("t", TestContext.Current.CancellationToken));
        Assert.Equal(retryAt, limited.RetryAt);
        await Assert.ThrowsAsync<PsnUnavailableException>(() => Client(new ScriptedHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway))).GetProfileAsync("t", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<PsnUnavailableException>(() => Client(new ScriptedHandler(_ => throw new HttpRequestException("offline"))).GetProfileAsync("t", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<PsnUnavailableException>(() => Client(new ScriptedHandler(_ => Json("<html>"))).GetProfileAsync("t", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Rate_limiter_allows_a_budget_per_window()
    {
        var clock = new ManualTimeProvider(Now);
        var limiter = new PsnRateLimiter(clock);
        for (var i = 0; i < PsnRateLimiter.MaxRequests; i++)
        {
            limiter.Acquire();
        }

        var exception = Assert.Throws<PsnRateLimitedException>(limiter.Acquire);
        Assert.Equal(Now + PsnRateLimiter.Window, exception.RetryAt);

        clock.Advance(PsnRateLimiter.Window);
        limiter.Acquire();
    }

    [Theory]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("  {\"npsso\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"}  ")]
    public void Npsso_is_accepted_bare_or_as_the_json_shown_by_sony(string input) =>
        Assert.Equal(new string('a', 64), PsnAccountService.ExtractNpsso(input));

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("{\"npsso\":\"short\"}")]
    [InlineData("{not json")]
    public void Malformed_npsso_is_rejected(string input) =>
        Assert.Throws<PlayStationHub.Application.Common.RequestValidationException>(() => PsnAccountService.ExtractNpsso(input));

    private static PsnClient Client(ScriptedHandler handler) =>
        new(new HttpClient(handler), new PsnRateLimiter(new ManualTimeProvider(Now)), new ManualTimeProvider(Now), NullLogger<PsnClient>.Instance);

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri(location);
        return response;
    }

    internal sealed record RecordedRequest(string Uri, string? Cookie, System.Net.Http.Headers.AuthenticationHeaderValue? Authorization, string Body);

    internal sealed class ScriptedHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        private int _next;

        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new(request.RequestUri!.ToString(), request.Headers.TryGetValues("Cookie", out var cookie) ? cookie.Single() : null, request.Headers.Authorization, body));
            return responses[Math.Min(_next++, responses.Length - 1)](request);
        }
    }
}
