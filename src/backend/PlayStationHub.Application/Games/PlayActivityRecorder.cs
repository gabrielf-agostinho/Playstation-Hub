using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Application.Games;

/// <summary>
/// Turns the title a console reports as running into play sessions: a session opens when a title appears and
/// ends at the last check that still saw it (the real end lies between that check and the next one).
/// </summary>
public sealed class PlayActivityRecorder(
    IPlaySessionRepository sessions,
    IGameRepository games,
    RemotePlaySessionManager remotePlay,
    TimeProvider timeProvider,
    ILogger<PlayActivityRecorder> logger)
{
    /// <summary>Call after a connectivity check; changes are saved by the caller's unit of work.</summary>
    public async Task ObserveAsync(GameConsole console, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(console);
        var now = timeProvider.GetUtcNow();
        var open = await sessions.FindOpenForConsoleAsync(console.Id, cancellationToken).ConfigureAwait(false);
        var running = console.RunningAppTitleId;

        if (open is not null && open.TitleId == running)
        {
            open.StillRunning(now);
            return;
        }

        if (open is not null)
        {
            open.Close();
            logger.LogInformation("Console {ConsoleId} stopped running {TitleId}", console.Id, open.TitleId);
        }

        if (running is null)
        {
            return;
        }

        var game = await games.FindByTitleIdAsync(running, cancellationToken).ConfigureAwait(false);
        var viaRemotePlay = remotePlay.Current?.ConsoleId == console.Id;
        sessions.Add(PlaySession.Observed(console.Id, game?.Id, running, console.RunningAppName ?? running, viaRemotePlay, now));
        game?.RecordPlayedAt(now);
        logger.LogInformation("Console {ConsoleId} is running {TitleId}", console.Id, running);
    }
}
