using PlayStationHub.Application.Monitoring;

namespace PlayStationHub.Api.Endpoints;

internal static class MonitoringSettingsEndpoints
{
    public static void MapMonitoringSettingsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/settings/monitoring").WithTags("Settings");

        group.MapGet("/", (MonitoringSettingsService service, CancellationToken cancellationToken) =>
            service.GetAsync(cancellationToken));

        group.MapPut("/", (UpdateMonitoringSettingsCommand command, MonitoringSettingsService service, CancellationToken cancellationToken) =>
            service.UpdateAsync(command, cancellationToken));
    }
}
