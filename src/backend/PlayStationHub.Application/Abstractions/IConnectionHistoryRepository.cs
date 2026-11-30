using PlayStationHub.Domain.History;

namespace PlayStationHub.Application.Abstractions;

public sealed record ConnectionHistoryFilter(
    Guid? ConsoleId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    IReadOnlyCollection<ConnectionEventKind> Kinds,
    int Skip,
    int Take);

public interface IConnectionHistoryRepository
{
    void Add(ConnectionEvent entry);

    /// <summary>Newest first.</summary>
    Task<(IReadOnlyList<ConnectionEvent> Items, int Total)> QueryAsync(ConnectionHistoryFilter filter, CancellationToken cancellationToken);

    Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
}
