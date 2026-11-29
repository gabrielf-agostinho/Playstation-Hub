using PlayStationHub.Application.Preferences;

namespace PlayStationHub.Api.Endpoints;

internal static class PreferencesEndpoints
{
    public static void MapPreferencesEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/settings/preferences").WithTags("Settings");

        group.MapGet("/", (PreferencesService service, CancellationToken cancellationToken) =>
            service.GetAsync(cancellationToken));

        group.MapPut("/", (UpdatePreferencesCommand command, PreferencesService service, CancellationToken cancellationToken) =>
            service.UpdateAsync(command, cancellationToken));
    }
}
