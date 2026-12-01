using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Application.Psn;

/// <summary>
/// Provides access tokens for PSN calls. The access token lives only in memory; the refresh token lives in the
/// secret store and is replaced whenever the PSN rotates it. Registered as a singleton.
/// </summary>
public sealed class PsnTokenProvider(
    IPsnClient client,
    ISecretStore secrets,
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    ILogger<PsnTokenProvider> logger) : IDisposable
{
    public const string RefreshTokenKey = "psn.refresh-token";

    /// <summary>Tokens are renewed this long before they expire, so a call never starts with a token about to lapse.</summary>
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromMinutes(2);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private (string Token, DateTimeOffset ExpiresAt)? _access;

    public void Dispose() => _gate.Dispose();

    /// <summary>Stores freshly issued tokens (after connecting).</summary>
    public async Task AcceptAsync(PsnTokens tokens, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        await secrets.SetAsync(RefreshTokenKey, tokens.RefreshToken, cancellationToken).ConfigureAwait(false);
        _access = (tokens.AccessToken, tokens.AccessTokenExpiresAt);
    }

    public async Task ForgetAsync(CancellationToken cancellationToken)
    {
        _access = null;
        await secrets.DeleteAsync(RefreshTokenKey, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a PSN call with a valid token, renewing it once if the PSN rejects it.</summary>
    /// <exception cref="PsnAuthenticationException">The account must be reconnected; it is marked as such.</exception>
    public async Task<T> ExecuteAsync<T>(Func<string, Task<T>> call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await call(await GetAccessTokenAsync(forceRefresh: false, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
        }
        catch (PsnAuthenticationException)
        {
            // The access token may have been revoked early; one renewal decides whether the account is still valid.
            return await call(await GetAccessTokenAsync(forceRefresh: true, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
        }
    }

    private async Task<string> GetAccessTokenAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && _access is { } access && access.ExpiresAt - ExpiryMargin > timeProvider.GetUtcNow())
            {
                return access.Token;
            }

            var refreshToken = await secrets.GetAsync(RefreshTokenKey, cancellationToken).ConfigureAwait(false)
                ?? throw await RequireReconnectAsync("A conta da PSN não está conectada.", cancellationToken).ConfigureAwait(false);

            PsnTokens tokens;
            try
            {
                tokens = await client.RefreshAsync(refreshToken, cancellationToken).ConfigureAwait(false);
            }
            catch (PsnAuthenticationException exception)
            {
                logger.LogWarning("PSN refused to renew the session; the account must be reconnected");
                await secrets.DeleteAsync(RefreshTokenKey, cancellationToken).ConfigureAwait(false);
                throw await RequireReconnectAsync("A sessão da PSN expirou. Conecte a conta novamente com um novo NPSSO.", cancellationToken, exception).ConfigureAwait(false);
            }

            await secrets.SetAsync(RefreshTokenKey, tokens.RefreshToken, cancellationToken).ConfigureAwait(false);
            _access = (tokens.AccessToken, tokens.AccessTokenExpiresAt);
            await using var scope = scopes.CreateAsyncScope();
            var account = await scope.ServiceProvider.GetRequiredService<IPsnAccountRepository>().FindAsync(cancellationToken).ConfigureAwait(false);
            if (account is not null)
            {
                account.CredentialsRenewed(tokens.RefreshTokenExpiresAt);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            logger.LogInformation("PSN session renewed");
            return tokens.AccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<PsnAuthenticationException> RequireReconnectAsync(string reason, CancellationToken cancellationToken, Exception? inner = null)
    {
        _access = null;
        await using var scope = scopes.CreateAsyncScope();
        var account = await scope.ServiceProvider.GetRequiredService<IPsnAccountRepository>().FindAsync(cancellationToken).ConfigureAwait(false);
        if (account is not null)
        {
            account.RequireReconnect(reason);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await scope.ServiceProvider.GetRequiredService<IHubEventPublisher>()
                .PsnAccountChangedAsync(PsnAccountDto.From(account), cancellationToken).ConfigureAwait(false);
        }

        return inner is null ? new PsnAuthenticationException(reason) : new PsnAuthenticationException(reason, inner);
    }
}
