using PlayStationHub.Domain.Trophies;

namespace PlayStationHub.Application.Abstractions;

public sealed record EarnedTrophyRow(Trophy Trophy, TrophyTitle Title);

public interface ITrophyRepository
{
    /// <summary>Loads the title with its trophies.</summary>
    Task<TrophyTitle?> FindByCommunicationIdAsync(string npCommunicationId, CancellationToken cancellationToken);

    Task<TrophyTitle?> FindAsync(Guid id, CancellationToken cancellationToken);

    void Add(TrophyTitle title);

    /// <param name="SearchText">Case-insensitive part of the title name.</param>
    Task<(IReadOnlyList<TrophyTitle> Items, int Total)> QueryTitlesAsync(string? searchText, int skip, int take, CancellationToken cancellationToken);

    /// <summary>Earned trophies, most recent first.</summary>
    Task<(IReadOnlyList<EarnedTrophyRow> Items, int Total)> QueryEarnedAsync(int skip, int take, CancellationToken cancellationToken);

    Task<Trophy?> FindTrophyAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Earned trophies by type across all titles, and titles at 100 %.</summary>
    Task<(int Bronze, int Silver, int Gold, int Platinum, int Titles, int Completed, double AverageProgress)> StatisticsAsync(CancellationToken cancellationToken);
}
