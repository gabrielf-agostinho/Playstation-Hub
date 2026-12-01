using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Games;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Api.Endpoints;

internal static class GameEndpoints
{
    public static void MapGameEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/games").WithTags("Games");

        // Enums arrive as the camelCase names the API returns; Minimal APIs would only accept the exact C# casing.
        group.MapGet("/", (string? search, string? platform, string? category, string? sort, int? page, int? pageSize, GameService games, CancellationToken cancellationToken) =>
            games.ListAsync(
                new GameQuery(
                    search,
                    ParseEnum<GamePlatform>(platform, "platform"),
                    category,
                    ParseEnum<GameSort>(sort, "sort") ?? GameSort.Title,
                    page ?? 1,
                    pageSize ?? 48),
                cancellationToken));

        group.MapGet("/{id:guid}", async Task<IResult> (Guid id, GameService games, CancellationToken cancellationToken) =>
            await games.GetAsync(id, cancellationToken).ConfigureAwait(false) is { } game ? TypedResults.Ok(game) : TypedResults.NotFound());

        group.MapPost("/", async (SaveGameCommand command, GameService games, CancellationToken cancellationToken) =>
        {
            var game = await games.AddAsync(command, cancellationToken).ConfigureAwait(false);
            return TypedResults.Created($"/api/games/{game.Id}", game);
        });

        group.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveGameCommand command, GameService games, CancellationToken cancellationToken) =>
            await games.UpdateAsync(id, command, cancellationToken).ConfigureAwait(false) is { } game ? TypedResults.Ok(game) : TypedResults.NotFound());

        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, GameService games, CancellationToken cancellationToken) =>
            await games.RemoveAsync(id, cancellationToken).ConfigureAwait(false) ? TypedResults.NoContent() : TypedResults.NotFound());

        group.MapGet("/{id:guid}/sessions", async Task<IResult> (Guid id, int? page, int? pageSize, GameService games, CancellationToken cancellationToken) =>
            await games.ListSessionsAsync(id, page ?? 1, pageSize ?? 20, cancellationToken).ConfigureAwait(false) is { } sessions
                ? TypedResults.Ok(sessions)
                : TypedResults.NotFound());

        group.MapPost("/{id:guid}/sessions", async Task<IResult> (Guid id, AddPlaySessionCommand command, GameService games, CancellationToken cancellationToken) =>
            await games.AddSessionAsync(id, command, cancellationToken).ConfigureAwait(false) is { } session
                ? TypedResults.Created($"/api/games/{id}/sessions", session)
                : TypedResults.NotFound());

        // Cookies are SameSite=Strict, so cross-site form posts cannot carry the session; antiforgery tokens add nothing here.
        group.MapPut("/{id:guid}/cover", async Task<IResult> (Guid id, IFormFile file, GameService games, CancellationToken cancellationToken) =>
        {
            await using var content = file.OpenReadStream();
            return await games.SetCoverAsync(id, content, file.ContentType, cancellationToken).ConfigureAwait(false) is { } game
                ? TypedResults.Ok(game)
                : TypedResults.NotFound();
        }).DisableAntiforgery();
    }

    private static T? ParseEnum<T>(string? value, string field)
        where T : struct, Enum =>
        string.IsNullOrWhiteSpace(value) ? null
        : Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed
        : throw new Application.Common.RequestValidationException(field, $"Valor inválido: {value}.");
}
