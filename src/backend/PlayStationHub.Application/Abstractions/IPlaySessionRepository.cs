using PlayStationHub.Domain.Games;

namespace PlayStationHub.Application.Abstractions;

public interface IPlaySessionRepository
{
    void Add(PlaySession session);

    Task<PlaySession?> FindOpenForConsoleAsync(Guid consoleId, CancellationToken cancellationToken);

    /// <summary>Newest first; matches by library entry or by title id (entries recorded before the game was added).</summary>
    Task<(IReadOnlyList<PlaySession> Items, int Total)> ListForGameAsync(Guid gameId, string? titleId, int skip, int take, CancellationToken cancellationToken);
}
