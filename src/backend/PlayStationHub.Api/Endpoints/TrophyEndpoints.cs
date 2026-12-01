using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Trophies;

namespace PlayStationHub.Api.Endpoints;

internal static class TrophyEndpoints
{
    public static void MapTrophyEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/trophies").WithTags("Achievements");

        group.MapGet("/summary", (TrophyService trophies, CancellationToken cancellationToken) => trophies.SummaryAsync(cancellationToken));

        group.MapGet("/titles", (string? search, int? page, int? pageSize, TrophyService trophies, CancellationToken cancellationToken) =>
            trophies.TitlesAsync(search, page ?? 1, pageSize ?? 24, cancellationToken));

        group.MapGet("/titles/{id:guid}", async Task<IResult> (Guid id, TrophyService trophies, CancellationToken cancellationToken) =>
            await trophies.TitleAsync(id, cancellationToken).ConfigureAwait(false) is { } title ? TypedResults.Ok(title) : TypedResults.NotFound());

        group.MapGet("/earned", (int? page, int? pageSize, TrophyService trophies, CancellationToken cancellationToken) =>
            trophies.EarnedAsync(page ?? 1, pageSize ?? 30, cancellationToken));

        group.MapGet("/{id:guid}/icon", async Task<IResult> (Guid id, TrophyService trophies, IImageCache images, HttpContext context, CancellationToken cancellationToken) =>
        {
            if (await trophies.IconAsync(id, cancellationToken).ConfigureAwait(false) is not { } imageId || images.Open(imageId) is not { } image)
            {
                return Results.NotFound();
            }

            context.Response.Headers.CacheControl = "private, max-age=604800";
            return Results.Stream(image.Content, image.ContentType);
        });
    }
}
