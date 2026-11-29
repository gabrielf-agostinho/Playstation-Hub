using PlayStationHub.Application.Consoles;

namespace PlayStationHub.Api.Endpoints;

internal static class ConsoleEndpoints
{
    public static void MapConsoleEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/consoles").WithTags("Consoles");

        group.MapGet("/", (ConsoleService service, CancellationToken cancellationToken) =>
            service.ListAsync(cancellationToken));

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

        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, ConsoleService service, CancellationToken cancellationToken) =>
            await service.RemoveAsync(id, cancellationToken).ConfigureAwait(false)
                ? TypedResults.NoContent()
                : TypedResults.NotFound());
    }
}
