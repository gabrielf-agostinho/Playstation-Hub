using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Integrations.PlayStation.Ddp;

namespace PlayStationHub.Integrations.PlayStation;

public static class DependencyInjection
{
    public static IServiceCollection AddPlayStationIntegration(this IServiceCollection services)
    {
        services.AddSingleton<IDdpSocketFactory, UdpDdpSocketFactory>();
        services.AddSingleton<IConsoleDiscoveryClient, DdpDiscoveryClient>();
        return services;
    }
}
