using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.History;
using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.Application.History;

public sealed record ConnectionEventDto(
    long Id,
    Guid ConsoleId,
    string ConsoleName,
    DateTimeOffset OccurredAt,
    ConnectionEventKind Kind,
    ConsoleState State,
    ConsoleState? PreviousState,
    NetworkReachability Reachability,
    string? Detail);

public sealed record ConnectionHistoryPage(IReadOnlyList<ConnectionEventDto> Items, int Page, int PageSize, int Total);

/// <param name="Kinds">Empty means every kind.</param>
public sealed record ConnectionHistoryQuery(
    Guid? ConsoleId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    IReadOnlyCollection<ConnectionEventKind>? Kinds,
    int Page = 1,
    int PageSize = 25);

public sealed class ConnectionHistoryService(
    IConnectionHistoryRepository history,
    IGameConsoleRepository consoles,
    MonitoringSettingsService settings,
    TimeProvider timeProvider,
    ILogger<ConnectionHistoryService> logger)
{
    public const int MaxPageSize = 100;

    public async Task<ConnectionHistoryPage> ListAsync(ConnectionHistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 1)
        {
            throw new RequestValidationException(nameof(query.Page), "A página deve ser 1 ou maior.");
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            throw new RequestValidationException(nameof(query.PageSize), $"O tamanho da página deve estar entre 1 e {MaxPageSize}.");
        }

        if (query.From is { } from && query.To is { } to && from > to)
        {
            throw new RequestValidationException(nameof(query.From), "O início do período deve ser anterior ao fim.");
        }

        var filter = new ConnectionHistoryFilter(
            query.ConsoleId,
            query.From,
            query.To,
            query.Kinds ?? [],
            (query.Page - 1) * query.PageSize,
            query.PageSize);
        var (items, total) = await history.QueryAsync(filter, cancellationToken).ConfigureAwait(false);
        var names = (await consoles.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(c => c.Id, c => c.Name);

        return new ConnectionHistoryPage(
            [.. items.Select(e => new ConnectionEventDto(
                e.Id,
                e.ConsoleId,
                names.GetValueOrDefault(e.ConsoleId, "Console removido"),
                e.OccurredAt,
                e.Kind,
                e.State,
                e.PreviousState,
                e.Reachability,
                e.Detail))],
            query.Page,
            query.PageSize,
            total);
    }

    /// <summary>Deletes entries older than the configured retention.</summary>
    public async Task<int> PurgeAsync(CancellationToken cancellationToken)
    {
        var retention = (await settings.GetCurrentAsync(cancellationToken).ConfigureAwait(false)).HistoryRetentionDays;
        if (retention < MonitoringSettings.MinimumRetentionDays)
        {
            // Never treat a missing or corrupt setting as "delete everything".
            logger.LogWarning("Skipping history cleanup: invalid retention of {RetentionDays} days", retention);
            return 0;
        }

        var deleted = await history.DeleteOlderThanAsync(timeProvider.GetUtcNow().AddDays(-retention), cancellationToken).ConfigureAwait(false);
        if (deleted > 0)
        {
            logger.LogInformation("Deleted {Count} connection history entries older than {RetentionDays} days", deleted, retention);
        }

        return deleted;
    }
}
