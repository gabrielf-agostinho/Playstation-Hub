using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Psn;
using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Application.Sync;

/// <summary>Imports the titles the account played, with play time, merging them with the local library.</summary>
public sealed class PsnLibrarySyncStep(
    IPsnClient client,
    PsnTokenProvider tokens,
    IPsnAccountRepository accounts,
    IGameRepository games,
    IPlaySessionRepository sessions,
    IImageCache images,
    IUnitOfWork unitOfWork,
    IHubEventPublisher eventPublisher,
    TimeProvider timeProvider,
    ILogger<PsnLibrarySyncStep> logger) : IPsnSyncStep
{
    public const int PageSize = 100;

    public PsnSyncPhase Phase => PsnSyncPhase.Library;

    public async Task RunAsync(IPsnSyncProgress progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var account = await accounts.FindAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new PsnAuthenticationException("A conta da PSN não está conectada.");

        await progress.PhaseAsync(PsnSyncPhase.Library, null).ConfigureAwait(false);
        var offset = 0;
        var processed = 0;
        while (true)
        {
            var current = offset;
            var page = await tokens.ExecuteAsync(token => client.GetPlayedGamesAsync(token, current, PageSize, cancellationToken), cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Items)
            {
                try
                {
                    await MergeAsync(item, cancellationToken).ConfigureAwait(false);
                }
                catch (DomainValidationException exception)
                {
                    progress.Problem($"{item.Name}: {exception.Message}");
                }
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            processed += page.Items.Count;
            await progress.AdvanceAsync(processed, page.Total).ConfigureAwait(false);

            if (page.NextOffset is not { } next || next <= offset || page.Items.Count == 0)
            {
                break;
            }

            offset = next;
        }

        account.LibrarySynced(timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("PSN library synchronized: {Count} titles", processed);
        await eventPublisher.GamesChangedAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static GamePlatform PlatformOf(string? category) => category switch
    {
        "ps5_native_game" => GamePlatform.Ps5,
        "ps4_game" => GamePlatform.Ps4,
        "pspc_game" => GamePlatform.Pc,
        _ => GamePlatform.Other,
    };

    private async Task MergeAsync(PsnPlayedGame item, CancellationToken cancellationToken)
    {
        var titleId = Game.TryNormalizeTitleId(item.TitleId)
            ?? throw new DomainValidationException("TitleId", $"identificador {item.TitleId} em formato desconhecido.");
        var data = new PsnGameData(titleId, item.Name, PlatformOf(item.Category), item.PlayDuration, item.PlayCount, item.FirstPlayedAt, item.LastPlayedAt);
        var now = timeProvider.GetUtcNow();

        var game = await games.FindByTitleIdAsync(titleId, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            // A manual entry without id is merged only when its name identifies it unambiguously.
            var candidates = await games.FindUnlinkedByNameAsync(Game.Searchable(item.Name), cancellationToken).ConfigureAwait(false);
            game = candidates.Count == 1 ? candidates[0] : null;
        }

        var cover = game?.CoverImageId is null && item.ImageUrl is { } url
            ? await images.CacheAsync(url, cancellationToken).ConfigureAwait(false)
            : null;

        if (game is null)
        {
            games.Add(Game.FromPsn(data, cover, now));
            return;
        }

        if (game.ApplyPsn(data, cover, now) is { } added)
        {
            sessions.Add(PlaySession.FromPsn(game.Id, game.TitleId, game.Title, added, item.LastPlayedAt, now));
        }
    }
}
