using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Psn;
using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Psn;
using PlayStationHub.Domain.Trophies;

namespace PlayStationHub.Application.Sync;

/// <summary>
/// Synchronizes trophies incrementally: a title's trophies are read only when the PSN says the list changed, and
/// each title is saved on its own, so a sync paused by the request budget resumes where it stopped.
/// </summary>
public sealed class PsnTrophySyncStep(
    IPsnClient client,
    PsnTokenProvider tokens,
    IPsnAccountRepository accounts,
    ITrophyRepository trophies,
    IImageCache images,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    IDomainEventPublisher domainEvents,
    TimeProvider timeProvider,
    ILogger<PsnTrophySyncStep> logger) : IPsnSyncStep
{
    public const int PageSize = 200;

    public PsnSyncPhase Phase => PsnSyncPhase.Trophies;

    public async Task RunAsync(IPsnSyncProgress progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new PsnAuthenticationException("A conta da PSN não está conectada.");

        // On the very first synchronization every earned trophy is "new"; announcing years of history would flood automations.
        var announce = account.LastTrophySyncAt is not null;
        var titles = await ReadTitlesAsync(cancellationToken).ConfigureAwait(false);
        await progress.PhaseAsync(PsnSyncPhase.Trophies, titles.Count).ConfigureAwait(false);

        var processed = 0;
        try
        {
            foreach (var remote in titles)
            {
                try
                {
                    await SyncTitleAsync(remote, announce, cancellationToken).ConfigureAwait(false);
                }
                catch (DomainValidationException exception)
                {
                    progress.Problem($"{remote.Name}: {exception.Message}");
                }
                catch (PsnUnavailableException exception)
                {
                    // One title failing (e.g. a delisted game) must not stop the others.
                    progress.Problem($"{remote.Name}: {exception.Message}");
                }

                await progress.AdvanceAsync(++processed).ConfigureAwait(false);
            }
        }
        finally
        {
            // Whatever was synchronized before a pause is visible right away.
            await eventPublisher.TrophiesChangedAsync(CancellationToken.None).ConfigureAwait(false);
        }

        account.TrophiesSynced(timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("PSN trophies synchronized for {Count} titles", processed);
    }

    internal static TrophyType? TypeOf(string? type) => type?.ToLowerInvariant() switch
    {
        "bronze" => TrophyType.Bronze,
        "silver" => TrophyType.Silver,
        "gold" => TrophyType.Gold,
        "platinum" => TrophyType.Platinum,
        _ => null,
    };

    private async Task<List<PsnTrophyTitle>> ReadTitlesAsync(CancellationToken cancellationToken)
    {
        var titles = new List<PsnTrophyTitle>();
        var offset = 0;
        while (true)
        {
            var current = offset;
            var page = await tokens.ExecuteAsync(token => client.GetTrophyTitlesAsync(token, current, PageSize, cancellationToken), cancellationToken).ConfigureAwait(false);
            titles.AddRange(page.Items);
            if (page.NextOffset is not { } next || next <= offset || page.Items.Count == 0)
            {
                return titles;
            }

            offset = next;
        }
    }

    private async Task SyncTitleAsync(PsnTrophyTitle remote, bool announce, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var title = await trophies.FindByCommunicationIdAsync(remote.NpCommunicationId, cancellationToken).ConfigureAwait(false);
        var needsTrophies = title?.NeedsTrophies(remote.LastUpdatedAt) ?? true;
        if (title is null)
        {
            title = TrophyTitle.Create(remote.NpCommunicationId, remote.NpServiceName, now);
            trophies.Add(title);
        }

        var icon = title.IconImageId is null && remote.IconUrl is { } url ? await images.CacheAsync(url, cancellationToken).ConfigureAwait(false) : null;
        title.ApplySummary(remote.Name, remote.Platform ?? string.Empty, icon, remote.Progress, Counts(remote.Defined), Counts(remote.Earned), remote.LastUpdatedAt);

        IReadOnlyList<Trophy> newlyEarned = [];
        if (needsTrophies)
        {
            var list = await tokens.ExecuteAsync(token => client.GetTrophiesAsync(token, remote.NpCommunicationId, remote.NpServiceName, cancellationToken), cancellationToken).ConfigureAwait(false);
            newlyEarned = title.ApplyTrophies(list.Select(Map).OfType<TrophyData>(), now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (announce)
        {
            foreach (var trophy in newlyEarned)
            {
                await domainEvents.PublishAsync(new TrophyEarned(title.Id, title.Name, trophy.Name, trophy.Type, trophy.EarnedAt, now), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static TrophyData? Map(PsnTrophy trophy) =>
        TypeOf(trophy.Type) is { } type
            ? new TrophyData(trophy.TrophyId, trophy.GroupId, type, trophy.Name ?? string.Empty, trophy.Detail, trophy.IconUrl, trophy.Hidden, trophy.Earned, trophy.EarnedAt, trophy.EarnedRate)
            : null;

    private static TrophyCounts Counts(int[] counts) => new(counts[0], counts[1], counts[2], counts[3]);
}
