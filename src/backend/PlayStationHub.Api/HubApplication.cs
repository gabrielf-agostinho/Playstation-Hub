using System.Text.Json;
using System.Text.Json.Serialization;
using PlayStationHub.Api.Endpoints;
using PlayStationHub.Api.ErrorHandling;
using PlayStationHub.Api.Hosting;
using PlayStationHub.Api.Realtime;
using PlayStationHub.Api.Security;
using PlayStationHub.Application;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Application.SystemStatus;
using PlayStationHub.Infrastructure;
using PlayStationHub.Infrastructure.Hosting;
using PlayStationHub.Infrastructure.Paths;
using PlayStationHub.Infrastructure.Persistence;
using PlayStationHub.Integrations.Chiaki;
using PlayStationHub.Integrations.PlayStation;
using PlayStationHub.Integrations.Psn;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace PlayStationHub.Api;

public static class HubApplication
{
    public static async Task<WebApplication> BuildAsync(string[] args, HubPaths paths, DesktopSession? desktopSession, Action<WebApplicationBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        paths.EnsureCreated();
        if (desktopSession is not null)
        {
            DesktopReadySignal.AnnouncePaths(paths);
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        ConfigureLogging(builder, paths, desktopSession is not null);

        var activeHostSettings = HostEnvironmentOverrides.Apply(new JsonHostSettingsStore(paths.HostSettingsFile).Load());
        builder.ConfigureEndpoints(activeHostSettings, paths, desktopSession is not null, new Serilog.Extensions.Logging.SerilogLoggerFactory(Log.Logger).CreateLogger("Startup"));

        var runtimeInfo = new HostRuntimeInfo(
            SystemEndpoints.GetVersion(),
            desktopSession is null ? HostMode.Standalone : HostMode.Desktop,
            DateTimeOffset.UtcNow,
            System.Runtime.InteropServices.RuntimeInformation.OSDescription);

        ConfigureServices(builder.Services, paths, activeHostSettings, runtimeInfo, desktopSession);
        configure?.Invoke(builder);

        var app = builder.Build();
        await DatabaseInitializer.InitializeAsync(app.Services, CancellationToken.None).ConfigureAwait(false);
        ConfigurePipeline(app, WebRoot.Resolve());

        if (desktopSession is not null)
        {
            DesktopReadySignal.Register(app, activeHostSettings);
        }

        app.Lifetime.ApplicationStopping.Register(() =>
            app.Services.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<EventsHub, IEventsClient>>()
                .Clients.All.ServerStopping().Wait(TimeSpan.FromSeconds(2)));

        Log.Information(
            "PlayStation Hub {Version} starting in {Mode} mode on {ListenAddress}:{Port}; data at {DataDirectory}",
            runtimeInfo.Version,
            runtimeInfo.Mode,
            activeHostSettings.ListenAddress,
            activeHostSettings.Port,
            paths.Data);

        return app;
    }

    private static void ConfigureLogging(WebApplicationBuilder builder, HubPaths paths, bool desktopMode)
    {
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Is(builder.Environment.IsDevelopment() ? LogEventLevel.Debug : LogEventLevel.Information)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                new CompactJsonFormatter(),
                Path.Combine(paths.Logs, "backend-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                fileSizeLimitBytes: 20 * 1024 * 1024,
                rollOnFileSizeLimit: true);

        // In desktop mode stdout is a control channel read by the shell, so human-readable logs go to stderr.
        configuration = desktopMode
            ? configuration.WriteTo.Console(standardErrorFromLevel: LogEventLevel.Verbose)
            : configuration.WriteTo.Console();

        Log.Logger = configuration.CreateLogger();
        builder.Services.AddSerilog();
    }

    private static void ConfigureServices(
        IServiceCollection services,
        HubPaths paths,
        HostSettings activeHostSettings,
        HostRuntimeInfo runtimeInfo,
        DesktopSession? desktopSession)
    {
        services.AddApplication();
        services.AddInfrastructure(paths);
        services.AddPlayStationIntegration();
        services.AddChiakiIntegration();
        services.AddPsnIntegration();

        services.AddSingleton(new ActiveHostSettings(activeHostSettings));
        services.AddSingleton(runtimeInfo);
        if (desktopSession is not null)
        {
            services.AddSingleton(desktopSession);
            services.AddHostedService<ParentProcessWatchdog>();
        }

        services.AddHubSecurity(paths);
        services.AddProblemDetails();
        services.AddExceptionHandler<ValidationExceptionHandler>();

        var enumConverter = new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false);
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(enumConverter));
        services.AddSignalR(options => options.EnableDetailedErrors = false)
            .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(enumConverter));
        services.AddSingleton<ConnectionRegistry>();
        services.AddSingleton<IHubEventPublisher, SignalRHubEventPublisher>();
        services.AddHostedService<ConsoleMonitorWorker>();
        services.AddHostedService<RemotePlayLifecycle>();
        services.AddHostedService<PsnSyncWorker>();

        services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(10));
    }

    private static void ConfigurePipeline(WebApplication app, WebRoot webRoot)
    {
        // Request logging wraps the exception handler so it records the final status code, not the raw exception.
        app.UseSerilogRequestLogging(options =>
            options.GetLevel = (context, _, exception) =>
                exception is not null || context.Response.StatusCode >= 500 ? LogEventLevel.Error : LogEventLevel.Debug);
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseSecurityHeaders();

        if (webRoot.FileProvider is not null)
        {
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = webRoot.FileProvider });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = webRoot.FileProvider,
                OnPrepareResponse = context =>
                {
                    if (context.File.Name == "index.html")
                    {
                        context.Context.Response.Headers.CacheControl = "no-cache";
                    }
                },
            });
        }
        else
        {
            Log.Warning("Web interface not found at {WebRoot}; only the API is available", webRoot.Path);
        }

        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();

        app.MapSystemEndpoints();
        app.MapAuthEndpoints();
        app.MapPreferencesEndpoints();
        app.MapHostSettingsEndpoints();
        app.MapConsoleEndpoints();
        app.MapMonitoringSettingsEndpoints();
        app.MapPairingEndpoints();
        app.MapRemotePlayEndpoints();
        app.MapPsnEndpoints();
        app.MapGameEndpoints();
        app.MapTrophyEndpoints();
        app.MapHub<EventsHub>(EventsHub.Path);

        app.MapFallback("/api/{**path}", () => Results.NotFound()).AllowAnonymous();
        app.MapFallback("/hubs/{**path}", () => Results.NotFound()).AllowAnonymous();
        if (webRoot.FileProvider is not null)
        {
            app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = webRoot.FileProvider }).AllowAnonymous();
        }
        else
        {
            app.MapFallback(() => Results.Text(
                "A interface web não foi compilada. Execute scripts/build.sh ou defina PSHUB_WEB_ROOT.",
                statusCode: StatusCodes.Status503ServiceUnavailable)).AllowAnonymous();
        }
    }
}
