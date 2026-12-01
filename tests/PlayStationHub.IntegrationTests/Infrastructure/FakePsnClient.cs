using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.IntegrationTests.Infrastructure;

/// <summary>Stands in for the PSN: tests never talk to Sony.</summary>
public sealed class FakePsnClient : IPsnClient
{
    public const string ValidNpsso = "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij1234";

    public int Refreshes { get; private set; }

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

    private static PsnTokens Tokens(string refresh) =>
        new("access-token", DateTimeOffset.UtcNow.AddHours(1), refresh, DateTimeOffset.UtcNow.AddDays(60));
}
