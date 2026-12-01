using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Infrastructure.Hosting;
using PlayStationHub.Infrastructure.Paths;
using PlayStationHub.Infrastructure.Persistence;
using PlayStationHub.Infrastructure.Persistence.Repositories;
using PlayStationHub.Infrastructure.Security;

namespace PlayStationHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, HubPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        services.AddSingleton(paths);
        services.AddDbContext<HubDbContext>(options =>
            options.UseSqlite($"Data Source={paths.DatabaseFile};Foreign Keys=True"));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<HubDbContext>());
        services.AddScoped<IUserPreferencesRepository, UserPreferencesRepository>();
        services.AddScoped<IGameConsoleRepository, GameConsoleRepository>();
        services.AddScoped<IMonitoringSettingsRepository, MonitoringSettingsRepository>();
        services.AddScoped<IConnectionHistoryRepository, ConnectionHistoryRepository>();
        services.AddScoped<IRemotePlaySettingsRepository, RemotePlaySettingsRepository>();
        services.AddScoped<IRemotePlaySessionRepository, RemotePlaySessionRepository>();
        services.AddScoped<IPsnAccountRepository, PsnAccountRepository>();
        services.AddScoped<IGameRepository, GameRepository>();
        services.AddScoped<IPlaySessionRepository, PlaySessionRepository>();
        services.AddScoped<ITrophyRepository, TrophyRepository>();
        services.AddSingleton<IImageCache>(provider => new Images.FileImageCache(
            Path.Combine(paths.Cache, "images"),
            new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) },
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Images.FileImageCache>>()));
        services.AddScoped<IAdministratorCredentialRepository, AdministratorCredentialRepository>();
        services.AddScoped<IDatabaseStatusProbe, DatabaseStatusProbe>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ISecretStore>(provider => SecretStoreFactory.Create(
            provider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()[SecretStoreFactory.ConfigurationKey],
            paths,
            provider.GetRequiredService<ISecretProtector>(),
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>().CreateLogger("Secrets")));
        services.AddSingleton<IHostSettingsStore>(new JsonHostSettingsStore(paths.HostSettingsFile));
        return services;
    }
}
