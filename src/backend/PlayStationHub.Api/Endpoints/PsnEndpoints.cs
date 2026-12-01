using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Psn;
using PlayStationHub.Application.Sync;

namespace PlayStationHub.Api.Endpoints;

internal static class PsnEndpoints
{
    public static void MapPsnEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/psn").WithTags("PlayStation Network");

        group.MapGet("/account", (PsnAccountService service, CancellationToken cancellationToken) => service.GetStatusAsync(cancellationToken));

        group.MapPost("/account", (ConnectPsnCommand command, PsnAccountService service, CancellationToken cancellationToken) =>
            Guarded<PsnAccountDto>(async () => await service.ConnectAsync(command, cancellationToken).ConfigureAwait(false)));

        group.MapPost("/account/refresh", (PsnAccountService service, CancellationToken cancellationToken) =>
            Guarded(async () => await service.RefreshProfileAsync(cancellationToken).ConfigureAwait(false)));

        group.MapDelete("/account", async (PsnAccountService service, CancellationToken cancellationToken) =>
        {
            await service.DisconnectAsync(cancellationToken).ConfigureAwait(false);
            return TypedResults.NoContent();
        });

        group.MapPut("/sync-settings", (ConfigurePsnSyncCommand command, PsnAccountService service, CancellationToken cancellationToken) =>
            Guarded(async () => await service.ConfigureSyncAsync(command, cancellationToken).ConfigureAwait(false)));

        group.MapGet("/sync", (PsnSyncService sync) => sync.Current);

        group.MapPost("/sync", async (PsnSyncService sync, CancellationToken cancellationToken) =>
            TypedResults.Accepted("/api/psn/sync", await sync.StartAsync(cancellationToken).ConfigureAwait(false)));

        routes.MapGet("/api/images/{id}", (string id, IImageCache images, HttpContext context) =>
        {
            if (images.Open(id) is not { } image)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "private, max-age=604800";
            return Results.Stream(image.Content, image.ContentType);
        }).WithTags("Images");
    }

    /// <summary>PSN failures are expected conditions with a message for the user, not server errors.</summary>
    private static async Task<IResult> Guarded<T>(Func<Task<T?>> action)
    {
        try
        {
            return await action().ConfigureAwait(false) is { } result ? TypedResults.Ok(result) : TypedResults.NotFound();
        }
        catch (PsnAuthenticationException exception)
        {
            return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status409Conflict, title: "Reconexão com a PSN necessária.");
        }
        catch (PsnRateLimitedException exception)
        {
            return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status429TooManyRequests, title: "Limite de requisições à PSN.");
        }
        catch (PsnUnavailableException exception)
        {
            return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway, title: "PSN indisponível.");
        }
    }
}
