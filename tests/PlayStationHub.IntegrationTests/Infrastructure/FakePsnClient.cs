using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.IntegrationTests.Infrastructure;

/// <summary>Stands in for the PSN: tests never talk to Sony.</summary>
public sealed class FakePsnClient : IPsnClient
{
    public const string ValidNpsso = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij1234";

    public int Refreshes { get; private set; }

    /// <summary>The titles the fake account played; tests change it between synchronizations.</summary>
    public List<PsnPlayedGame> PlayedGames { get; } = [];

    public List<PsnTrophyTitle> TrophyTitles { get; } = [];

    public Dictionary<string, List<PsnTrophy>> Trophies { get; } = [];

    /// <summary>How many times trophies were read per title, to verify incremental synchronization.</summary>
    public Dictionary<string, int> TrophyReads { get; } = [];

    /// <summary>When set, reading trophies of this title fails as if the request budget ran out.</summary>
    public string? RateLimitOn { get; set; }

    /// <summary>Page size the fake uses, to exercise pagination with few items.</summary>
    public int PageSize { get; set; } = 2;

    /// <summary>When true, the PSN refuses every token (expired session).</summary>
    public bool SessionRevoked { get; set; }

    public Task<PsnTokens> ExchangeNpssoAsync(string npsso, CancellationToken cancellationToken) =>
        npsso == ValidNpsso
            ? Task.FromResult(Tokens("refresh-1"))
            : throw new PsnAuthenticationException("A PSN não aceitou o NPSSO.");

    public Task<PsnTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        Refreshes++;
        return SessionRevoked
            ? throw new PsnAuthenticationException("A PSN recusou as credenciais.")
            : Task.FromResult(Tokens($"refresh-{Refreshes + 1}"));
    }

    public Task<PsnRemoteProfile> GetProfileAsync(string accessToken, CancellationToken cancellationToken) =>
        SessionRevoked
            ? throw new PsnAuthenticationException("A PSN recusou o acesso.")
            : Task.FromResult(new PsnRemoteProfile("Jogador_123", null, true, 431, 56, 5, 900, 250, 80, 12));

    public Task<PsnPage<PsnPlayedGame>> GetPlayedGamesAsync(string accessToken, int offset, int limit, CancellationToken cancellationToken)
    {
        if (SessionRevoked)
        {
            throw new PsnAuthenticationException("A PSN recusou o acesso.");
        }

        var size = Math.Min(limit, PageSize);
        var items = PlayedGames.Skip(offset).Take(size).ToList();
        int? next = offset + items.Count < PlayedGames.Count ? offset + items.Count : null;
        return Task.FromResult(new PsnPage<PsnPlayedGame>(items, PlayedGames.Count, next));
    }

    public Task<PsnPage<PsnTrophyTitle>> GetTrophyTitlesAsync(string accessToken, int offset, int limit, CancellationToken cancellationToken)
    {
        var items = TrophyTitles.Skip(offset).Take(Math.Min(limit, PageSize)).ToList();
        int? next = offset + items.Count < TrophyTitles.Count ? offset + items.Count : null;
        return Task.FromResult(new PsnPage<PsnTrophyTitle>(items, TrophyTitles.Count, next));
    }

    public Task<IReadOnlyList<PsnTrophy>> GetTrophiesAsync(string accessToken, string npCommunicationId, string npServiceName, CancellationToken cancellationToken)
    {
        if (npCommunicationId == RateLimitOn)
        {
            throw new PsnRateLimitedException("Limite atingido.") { RetryAt = DateTimeOffset.UtcNow.AddMinutes(15) };
        }

        TrophyReads[npCommunicationId] = TrophyReads.GetValueOrDefault(npCommunicationId) + 1;
        return Task.FromResult<IReadOnlyList<PsnTrophy>>(Trophies.GetValueOrDefault(npCommunicationId) ?? []);
    }

    private static PsnTokens Tokens(string refresh) =>
        new("access-token", DateTimeOffset.UtcNow.AddHours(1), refresh, DateTimeOffset.UtcNow.AddDays(60));
}
