using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Application.RemotePlay;

public sealed class RemotePlayStatusService(
    RemotePlayReadinessService readiness,
    RemotePlaySettingsService settings,
    RemotePlaySessionManager sessions)
{
    public async Task<RemotePlayStatusDto> GetAsync(CancellationToken cancellationToken)
    {
        var (installation, graphical, configLocation, consoles) = await readiness.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        return new RemotePlayStatusDto(
            installation is null ? null : ChiakiInstallationDto.From(installation),
            graphical,
            configLocation,
            await settings.GetAsync(cancellationToken).ConfigureAwait(false),
            consoles,
            sessions.Current);
    }
}

public sealed class RemotePlayHistoryService(IRemotePlaySessionRepository sessions, IGameConsoleRepository consoles)
{
    public const int MaxPageSize = 100;

    public async Task<RemotePlaySessionPage> ListAsync(Guid? consoleId, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1)
        {
            throw new Common.RequestValidationException("Page", "A página deve ser 1 ou maior.");
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            throw new Common.RequestValidationException("PageSize", $"O tamanho da página deve estar entre 1 e {MaxPageSize}.");
        }

        var (items, total) = await sessions.QueryAsync(consoleId, (page - 1) * pageSize, pageSize, cancellationToken).ConfigureAwait(false);
        var names = (await consoles.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(c => c.Id, c => c.Name);
        return new RemotePlaySessionPage(
            [.. items.Select(s => RemotePlaySessionDto.From(s, names.GetValueOrDefault(s.ConsoleId, "Console removido")))],
            page,
            pageSize,
            total);
    }
}
