namespace PlayStationHub.Application.Abstractions;

public sealed record PsnTokens(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset? RefreshTokenExpiresAt);

/// <summary>The account's profile as returned by the PSN; image addresses are remote and not yet cached.</summary>
public sealed record PsnRemoteProfile(
    string OnlineId,
    Uri? AvatarUrl,
    bool IsPlus,
    int? TrophyLevel,
    int? TrophyProgress,
    int? TrophyTier,
    int? Bronze,
    int? Silver,
    int? Gold,
    int? Platinum);

/// <summary>The PSN rejected the credentials (invalid NPSSO, expired or revoked refresh token, 401).</summary>
public sealed class PsnAuthenticationException : Exception
{
    public PsnAuthenticationException()
    {
    }

    public PsnAuthenticationException(string message)
        : base(message)
    {
    }

    public PsnAuthenticationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The PSN could not be reached or answered with an error; already synchronized data stays usable.</summary>
public sealed class PsnUnavailableException : Exception
{
    public PsnUnavailableException()
    {
    }

    public PsnUnavailableException(string message)
        : base(message)
    {
    }

    public PsnUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The hub's own request budget (or the PSN's 429) says to wait.</summary>
public sealed class PsnRateLimitedException : Exception
{
    public PsnRateLimitedException()
    {
    }

    public PsnRateLimitedException(string message)
        : base(message)
    {
    }

    public PsnRateLimitedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public DateTimeOffset? RetryAt { get; init; }
}

/// <summary>Unofficial PSN endpoints, see docs/psn-integration.md. Every call counts against the hub's rate limit.</summary>
public interface IPsnClient
{
    /// <summary>Exchanges an NPSSO for tokens. The NPSSO is used for this call only and never stored.</summary>
    Task<PsnTokens> ExchangeNpssoAsync(string npsso, CancellationToken cancellationToken);

    Task<PsnTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task<PsnRemoteProfile> GetProfileAsync(string accessToken, CancellationToken cancellationToken);
}
