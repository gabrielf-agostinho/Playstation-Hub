using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Chiaki;

public static class DependencyInjection
{
    public static IServiceCollection AddChiakiIntegration(this IServiceCollection services)
    {
        services.AddSingleton<IChiakiConfigSource, ChiakiConfigSource>();
        return services;
    }
}
