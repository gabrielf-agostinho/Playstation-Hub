using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Application.Psn;

public sealed record PsnAccountDto(
    string OnlineId,
    string? AvatarImageId,
    bool IsPlus,
    int? TrophyLevel,
    int? TrophyProgress,
    int? TrophyTier,
    TrophyCounts? EarnedTrophies,
    PsnAccountStatus Status,
    string? LastError,
    DateTimeOffset ConnectedAt,
    DateTimeOffset ProfileSyncedAt,
    DateTimeOffset? RefreshTokenExpiresAt,
    bool SyncEnabled,
    int SyncIntervalHours,
    DateTimeOffset? LastLibrarySyncAt,
    DateTimeOffset? LastTrophySyncAt)
{
    public static PsnAccountDto From(PsnAccount account) => new(
        account.OnlineId,
        account.AvatarImageId,
        account.IsPlus,
        account.TrophyLevel,
        account.TrophyProgress,
        account.TrophyTier,
        account.EarnedTrophies,
        account.Status,
        account.LastError,
        account.ConnectedAt,
        account.ProfileSyncedAt,
        account.RefreshTokenExpiresAt,
        account.SyncEnabled,
        account.SyncIntervalHours,
        account.LastLibrarySyncAt,
        account.LastTrophySyncAt);
}

public sealed record ConfigurePsnSyncCommand(bool Enabled, int IntervalHours);

/// <param name="Account">Null when no account is connected.</param>
/// <param name="SecretStorage">Where credentials are kept, so the user knows when the fallback is in use.</param>
public sealed record PsnStatusDto(PsnAccountDto? Account, SecretStoreKind SecretStorageKind, string SecretStorage);

/// <param name="AcceptRisks">The user confirmed they understand the integration is unofficial (see docs/psn-integration.md).</param>
public sealed record ConnectPsnCommand(string Npsso, bool AcceptRisks);

public sealed partial class PsnAccountService(
    IPsnAccountRepository accounts,
    IPsnClient client,
    PsnTokenProvider tokens,
    IImageCache images,
    ISecretStore secrets,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<PsnAccountService> logger)
{
    public async Task<PsnStatusDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false);
        return new PsnStatusDto(account is null ? null : PsnAccountDto.From(account), secrets.Kind, secrets.Description);
    }

    public async Task<PsnAccountDto> ConnectAsync(ConnectPsnCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!command.AcceptRisks)
        {
            throw new RequestValidationException(nameof(command.AcceptRisks), "Confirme que entendeu os riscos da integração não oficial com a PSN.");
        }

        var npsso = ExtractNpsso(command.Npsso);
        PsnTokens issued;
        try
        {
            issued = await client.ExchangeNpssoAsync(npsso, cancellationToken).ConfigureAwait(false);
        }
        catch (PsnAuthenticationException)
        {
            throw new RequestValidationException(nameof(command.Npsso), "A PSN não aceitou este NPSSO. Ele pode ter expirado: entre em playstation.com e copie um novo.");
        }

        await tokens.AcceptAsync(issued, cancellationToken).ConfigureAwait(false);
        PsnProfileData profile;
        try
        {
            profile = await ReadProfileAsync(issued.AccessToken, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Without a profile there is no account to show; do not keep credentials for it.
            await tokens.ForgetAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        var now = timeProvider.GetUtcNow();
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            account = PsnAccount.Connect(profile, issued.RefreshTokenExpiresAt, now);
            accounts.Add(account);
        }
        else
        {
            account.ApplyProfile(profile, now);
            account.CredentialsRenewed(issued.RefreshTokenExpiresAt);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("PSN account {OnlineId} connected", account.OnlineId);
        return await PublishAsync(account, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Re-reads the profile from the PSN. Returns null when no account is connected.</summary>
    public async Task<PsnAccountDto?> RefreshProfileAsync(CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return null;
        }

        var profile = await tokens.ExecuteAsync(token => ReadProfileAsync(token, cancellationToken), cancellationToken).ConfigureAwait(false);
        account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false) ?? account;
        account.ApplyProfile(profile, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await PublishAsync(account, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PsnAccountDto?> ConfigureSyncAsync(ConfigurePsnSyncCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return null;
        }

        account.ConfigureSync(command.Enabled, command.IntervalHours);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await PublishAsync(account, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Forgets the credentials and the account. Data already synchronized (games, trophies) is kept.</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        await tokens.ForgetAsync(cancellationToken).ConfigureAwait(false);
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false);
        if (account is not null)
        {
            accounts.Remove(account);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        logger.LogInformation("PSN account disconnected");
        await eventPublisher.PsnAccountChangedAsync(null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Accepts the bare 64-character token or the whole JSON shown by Sony's page ({"npsso":"…"}).</summary>
    internal static string ExtractNpsso(string? input)
    {
        var text = input?.Trim() ?? string.Empty;
        if (text.StartsWith('{'))
        {
            try
            {
                using var json = JsonDocument.Parse(text);
                text = json.RootElement.TryGetProperty("npsso", out var value) ? value.GetString() ?? string.Empty : string.Empty;
            }
            catch (JsonException)
            {
                text = string.Empty;
            }
        }

        return NpssoPattern().IsMatch(text)
            ? text
            : throw new RequestValidationException("Npsso", "Cole o NPSSO de 64 caracteres (ou o texto completo exibido pela página da Sony).");
    }

    private async Task<PsnProfileData> ReadProfileAsync(string accessToken, CancellationToken cancellationToken)
    {
        var remote = await client.GetProfileAsync(accessToken, cancellationToken).ConfigureAwait(false);
        var avatar = remote.AvatarUrl is null ? null : await images.CacheAsync(remote.AvatarUrl, cancellationToken).ConfigureAwait(false);
        var trophies = remote is { Bronze: { } b, Silver: { } s, Gold: { } g, Platinum: { } p } ? new TrophyCounts(b, s, g, p) : null;
        return new PsnProfileData(remote.OnlineId, avatar, remote.IsPlus, remote.TrophyLevel, remote.TrophyProgress, remote.TrophyTier, trophies);
    }

    private async Task<PsnAccountDto> PublishAsync(PsnAccount account, CancellationToken cancellationToken)
    {
        var dto = PsnAccountDto.From(account);
        await eventPublisher.PsnAccountChangedAsync(dto, cancellationToken).ConfigureAwait(false);
        return dto;
    }

    [GeneratedRegex("^[A-Za-z0-9]{64}$")]
    private static partial Regex NpssoPattern();
}
