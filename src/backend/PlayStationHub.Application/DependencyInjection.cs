using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Consoles;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Application.History;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.Monitoring;
using PlayStationHub.Application.Pairing;
using PlayStationHub.Application.Events;
using PlayStationHub.Application.Games;
using PlayStationHub.Application.Preferences;
using PlayStationHub.Application.Psn;
using PlayStationHub.Application.RemotePlay;
using PlayStationHub.Application.Security;
using PlayStationHub.Application.Sync;
using PlayStationHub.Application.Trophies;
using PlayStationHub.Application.Wake;
using PlayStationHub.Application.SystemStatus;

namespace PlayStationHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<PreferencesService>();
        services.AddScoped<AdministratorAccountService>();
        services.AddScoped<HostSettingsService>();
        services.AddScoped<SystemStatusService>();
        services.AddScoped<ConsoleService>();
        services.AddSingleton<ConsoleDiscoveryService>();
        services.AddScoped<MonitoringSettingsService>();
        services.AddScoped<ConsoleMonitorService>();
        services.AddScoped<ConnectionHistoryService>();
        services.AddScoped<PairingService>();
        services.AddScoped<WakeService>();
        services.AddSingleton<IDomainEventPublisher, DomainEventPublisher>();
        services.AddScoped<RemotePlaySettingsService>();
        services.AddScoped<RemotePlayReadinessService>();
        services.AddScoped<RemotePlayStatusService>();
        services.AddScoped<RemotePlayHistoryService>();
        services.AddSingleton<RemotePlaySessionManager>();
        services.AddSingleton<PsnTokenProvider>();
        services.AddScoped<PsnAccountService>();
        services.AddScoped<GameService>();
        services.AddScoped<PlayActivityRecorder>();
        services.AddSingleton<PsnSyncService>();
        services.AddScoped<IPsnSyncStep, PsnLibrarySyncStep>();
        services.AddScoped<IPsnSyncStep, PsnTrophySyncStep>();
        services.AddScoped<TrophyService>();
        return services;
    }
}
