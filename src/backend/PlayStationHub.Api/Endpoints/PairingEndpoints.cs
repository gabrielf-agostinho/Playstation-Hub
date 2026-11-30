using PlayStationHub.Application.Pairing;

namespace PlayStationHub.Api.Endpoints;

internal static class PairingEndpoints
{
    public static void MapPairingEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/consoles").WithTags("Pairing");

        // POST because the client may send the contents of a Chiaki.conf file; the response never contains keys.
        group.MapPost("/pairing/chiaki/hosts", (ChiakiHostsQuery query, PairingService pairing, CancellationToken cancellationToken) =>
            pairing.ListChiakiHostsAsync(query, cancellationToken));

        group.MapPost("/{id:guid}/pairing/chiaki", async Task<IResult> (Guid id, ImportChiakiPairingCommand command, PairingService pairing, CancellationToken cancellationToken) =>
            await pairing.ImportFromChiakiAsync(id, command, cancellationToken).ConfigureAwait(false) is { } console
                ? TypedResults.Ok(console)
                : TypedResults.NotFound());

        group.MapDelete("/{id:guid}/pairing", async Task<IResult> (Guid id, PairingService pairing, CancellationToken cancellationToken) =>
            await pairing.RemoveAsync(id, cancellationToken).ConfigureAwait(false) is { } console
                ? TypedResults.Ok(console)
                : TypedResults.NotFound());
    }
}
