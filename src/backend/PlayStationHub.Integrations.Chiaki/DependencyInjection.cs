using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Chiaki;

public static class DependencyInjection
{
    public static IServiceCollection AddChiakiIntegration(this IServiceCollection services)
    {
        services.AddSingleton<IChiakiConfigSource, ChiakiConfigSource>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<IChiakiInstallationDetector, ChiakiInstallationDetector>();
        services.AddSingleton<IRemotePlayClient, ChiakiRemotePlayClient>();
        return services;
    }
}
