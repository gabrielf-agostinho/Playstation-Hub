using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.RemotePlay;

namespace PlayStationHub.Api.Endpoints;

internal static class RemotePlayEndpoints
{
    public sealed record StartSessionRequest(Guid ConsoleId);

    public static void MapRemotePlayEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/remote-play").WithTags("Remote Play");

        group.MapGet("/status", (RemotePlayStatusService status, CancellationToken cancellationToken) =>
            status.GetAsync(cancellationToken));

        group.MapGet("/sessions", (Guid? consoleId, int? page, int? pageSize, RemotePlayHistoryService history, CancellationToken cancellationToken) =>
            history.ListAsync(consoleId, page ?? 1, pageSize ?? 20, cancellationToken));

        group.MapPost("/sessions", async Task<IResult> (StartSessionRequest request, RemotePlaySessionManager sessions, CancellationToken cancellationToken) =>
        {
            try
            {
                var session = await sessions.StartAsync(request.ConsoleId, cancellationToken).ConfigureAwait(false);
                return TypedResults.Created($"/api/remote-play/sessions/{session.Id}", session);
            }
            catch (RemotePlayConsoleNotFoundException)
            {
                return TypedResults.NotFound();
            }
            catch (RemotePlayBusyException exception)
            {
                return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status409Conflict);
            }
            catch (RemotePlayLaunchException exception)
            {
                return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway, title: "Falha ao iniciar o Chiaki-ng.");
            }
        });

        group.MapPost("/sessions/{id:guid}/stop", async Task<IResult> (Guid id, RemotePlaySessionManager sessions, CancellationToken cancellationToken) =>
            await sessions.StopAsync(id, cancellationToken).ConfigureAwait(false)
                ? TypedResults.NoContent()
                : TypedResults.NotFound());

        var settings = routes.MapGroup("/api/settings/remote-play").WithTags("Settings");
        settings.MapGet("/", (RemotePlaySettingsService service, CancellationToken cancellationToken) => service.GetAsync(cancellationToken));
        settings.MapPut("/", (UpdateRemotePlaySettingsCommand command, RemotePlaySettingsService service, CancellationToken cancellationToken) =>
            service.UpdateAsync(command, cancellationToken));
    }
}
