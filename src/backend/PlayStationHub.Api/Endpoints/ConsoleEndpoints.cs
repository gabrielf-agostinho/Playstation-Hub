using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.History;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Application.Wake;
using PlayStationHub.Domain.History;

namespace PlayStationHub.Api.Endpoints;

internal static class ConsoleEndpoints
{
    public static void MapConsoleEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/consoles").WithTags("Consoles");

        group.MapGet("/", (ConsoleService service, CancellationToken cancellationToken) =>
            service.ListAsync(cancellationToken));

        // Discovery is a single, server-wide scan: clients start it, follow it over SignalR, and may cancel it.
        group.MapGet("/discovery", (ConsoleDiscoveryService discovery) => discovery.Current);

        group.MapPost("/discovery", async (ConsoleDiscoveryService discovery, CancellationToken cancellationToken) =>
            TypedResults.Accepted("/api/consoles/discovery", await discovery.StartAsync(cancellationToken).ConfigureAwait(false)));

        group.MapDelete("/discovery", (ConsoleDiscoveryService discovery) =>
        {
            discovery.Cancel();
            return TypedResults.Accepted("/api/consoles/discovery");
        });

        group.MapGet("/history", (
            Guid? consoleId,
            DateTimeOffset? from,
            DateTimeOffset? to,
            bool? includeChecks,
            int? page,
            int? pageSize,
            ConnectionHistoryService history,
            CancellationToken cancellationToken) =>
        {
            // Periodic checks dominate the history; by default only transitions and actions are listed.
            IReadOnlyCollection<ConnectionEventKind> kinds = includeChecks == true
                ? []
                : [ConnectionEventKind.StateChanged, ConnectionEventKind.WakeRequested, ConnectionEventKind.WakeSucceeded, ConnectionEventKind.WakeFailed];
            return history.ListAsync(new ConnectionHistoryQuery(consoleId, from, to, kinds, page ?? 1, pageSize ?? 25), cancellationToken);
        });

        group.MapGet("/{id:guid}", async Task<IResult> (Guid id, ConsoleService service, CancellationToken cancellationToken) =>
            await service.GetAsync(id, cancellationToken).ConfigureAwait(false) is { } console
                ? TypedResults.Ok(console)
                : TypedResults.NotFound());

        group.MapPost("/", async (SaveConsoleCommand command, ConsoleService service, CancellationToken cancellationToken) =>
        {
            var console = await service.RegisterAsync(command, cancellationToken).ConfigureAwait(false);
            return TypedResults.Created($"/api/consoles/{console.Id}", console);
        });

        group.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveConsoleCommand command, ConsoleService service, CancellationToken cancellationToken) =>
            await service.UpdateAsync(id, command, cancellationToken).ConfigureAwait(false) is { } console
                ? TypedResults.Ok(console)
                : TypedResults.NotFound());

        group.MapPost("/{id:guid}/check", async Task<IResult> (Guid id, ConsoleMonitorService monitor, CancellationToken cancellationToken) =>
            await monitor.CheckAsync(id, cancellationToken).ConfigureAwait(false) is { } console
                ? TypedResults.Ok(console)
                : TypedResults.NotFound());

        group.MapPost("/{id:guid}/wake", async Task<IResult> (Guid id, WakeService wake, CancellationToken cancellationToken) =>
        {
            try
            {
                return await wake.WakeAsync(id, cancellationToken).ConfigureAwait(false) is { } result
                    ? TypedResults.Ok(result)
                    : TypedResults.NotFound();
            }
            catch (WakeInProgressException exception)
            {
                return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status409Conflict);
            }
        });

        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, ConsoleService service, CancellationToken cancellationToken) =>
            await service.RemoveAsync(id, cancellationToken).ConfigureAwait(false)
                ? TypedResults.NoContent()
                : TypedResults.NotFound());
    }
}
