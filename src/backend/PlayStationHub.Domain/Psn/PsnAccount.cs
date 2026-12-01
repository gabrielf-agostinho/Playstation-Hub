using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Psn;

public enum PsnAccountStatus
{
    Connected = 0,

    /// <summary>Sony no longer accepts the stored credentials; the user must provide a new NPSSO.</summary>
    ReconnectRequired = 1,
}

/// <summary>The PlayStation Network account connected to the hub. Credentials are not here: they live in the secret store.</summary>
public sealed class PsnAccount
{
    public const int SingletonId = 1;
    public const int OnlineIdMaxLength = 32;
    public const int ErrorMaxLength = 300;

    private PsnAccount()
    {
        OnlineId = string.Empty;
    }

    public int Id { get; private set; }

    public string OnlineId { get; private set; }

    /// <summary>Id of the avatar in the hub's local image cache.</summary>
    public string? AvatarImageId { get; private set; }

    public bool IsPlus { get; private set; }

    public int? TrophyLevel { get; private set; }

    public int? TrophyProgress { get; private set; }

    public int? TrophyTier { get; private set; }

    public TrophyCounts? EarnedTrophies { get; private set; }

    public PsnAccountStatus Status { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset ConnectedAt { get; private set; }

    /// <summary>When the profile was last confirmed with the PSN.</summary>
    public DateTimeOffset ProfileSyncedAt { get; private set; }

    public DateTimeOffset? RefreshTokenExpiresAt { get; private set; }

    public static PsnAccount Connect(PsnProfileData profile, DateTimeOffset? refreshTokenExpiresAt, DateTimeOffset now)
    {
        var account = new PsnAccount { Id = SingletonId, ConnectedAt = now };
        account.ApplyProfile(profile, now);
        account.CredentialsRenewed(refreshTokenExpiresAt);
        return account;
    }

    public void ApplyProfile(PsnProfileData profile, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var onlineId = profile.OnlineId?.Trim() ?? string.Empty;
        if (onlineId.Length is 0 or > OnlineIdMaxLength)
        {
            throw new DomainValidationException(nameof(OnlineId), "A PSN devolveu um perfil sem ID online válido.");
        }

        OnlineId = onlineId;
        AvatarImageId = profile.AvatarImageId;
        IsPlus = profile.IsPlus;
        TrophyLevel = profile.TrophyLevel;
        TrophyProgress = profile.TrophyProgress;
        TrophyTier = profile.TrophyTier;
        EarnedTrophies = profile.EarnedTrophies;
        ProfileSyncedAt = now;
        Status = PsnAccountStatus.Connected;
        LastError = null;
    }

    public void CredentialsRenewed(DateTimeOffset? refreshTokenExpiresAt)
    {
        RefreshTokenExpiresAt = refreshTokenExpiresAt;
        Status = PsnAccountStatus.Connected;
        LastError = null;
    }

    public void RequireReconnect(string reason)
    {
        Status = PsnAccountStatus.ReconnectRequired;
        LastError = reason.Length > ErrorMaxLength ? reason[..ErrorMaxLength] : reason;
    }
}

public sealed record TrophyCounts(int Bronze, int Silver, int Gold, int Platinum)
{
    public int Total => Bronze + Silver + Gold + Platinum;
}

/// <summary>Profile values as read from the PSN, after the avatar was stored in the local image cache.</summary>
public sealed record PsnProfileData(
    string OnlineId,
    string? AvatarImageId,
    bool IsPlus,
    int? TrophyLevel,
    int? TrophyProgress,
    int? TrophyTier,
    TrophyCounts? EarnedTrophies);
