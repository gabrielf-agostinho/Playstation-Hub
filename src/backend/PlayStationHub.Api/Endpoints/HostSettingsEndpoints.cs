using PlayStationHub.Application.Hosting;

namespace PlayStationHub.Api.Endpoints;

internal static class HostSettingsEndpoints
{
    public static void MapHostSettingsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/settings/host").WithTags("Settings");

        group.MapGet("/", (HostSettingsService service) => service.Get());

        group.MapPut("/", (UpdateHostSettingsCommand command, HostSettingsService service, CancellationToken cancellationToken) =>
            service.UpdateAsync(command, cancellationToken));
    }
}
