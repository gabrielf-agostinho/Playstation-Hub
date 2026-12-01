using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PlayStationHub.Api;
using PlayStationHub.Api.Hosting;
using PlayStationHub.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using PlayStationHub.Infrastructure.Paths;
using PlayStationHub.Infrastructure.Persistence;
using PlayStationHub.Infrastructure.Security;

namespace PlayStationHub.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real application pipeline (SQLite, migrations, auth, SignalR) on an in-memory server,
/// with its data isolated in a temporary directory.
/// </summary>
public sealed class HubTestHost : IAsyncDisposable
{
    public static readonly IPAddress LanAddress = IPAddress.Parse("192.168.1.50");

    private readonly bool _ownsDirectory;

    private HubTestHost(WebApplication app, string root, bool ownsDirectory, DesktopSession? desktop)
    {
        App = app;
        Root = root;
        _ownsDirectory = ownsDirectory;
        Desktop = desktop;
    }

    public WebApplication App { get; }

    public string Root { get; }

    public DesktopSession? Desktop { get; }

    public TestServer Server => App.GetTestServer();

    public static async Task<HubTestHost> StartAsync(string? root = null, DesktopSession? desktop = null, Action<IServiceCollection>? services = null)
    {
        var ownsDirectory = root is null;
        root ??= Directory.CreateTempSubdirectory("pshub-it-").FullName;
        var paths = HubPaths.Resolve(name => name == HubPaths.HomeEnvironmentVariable ? root : null, AppContext.BaseDirectory, OperatingSystem.IsWindows(), root);

        var app = await HubApplication.BuildAsync([], paths, desktop, builder =>
        {
            builder.WebHost.UseTestServer();

            // Never touch the developer's keyring from tests.
            builder.Configuration["Secrets:Store"] = "file";
            builder.Services.AddSingleton<IPasswordHasher>(new Pbkdf2PasswordHasher(iterations: 1_000));
            builder.Services.AddSingleton<IStartupFilter, RemoteAddressStartupFilter>();
            // Tests never touch the real network; individual tests replace the probe to script answers.
            builder.Services.AddSingleton<IConsoleProbe>(new FakeConsoleProbe());
            builder.Services.AddSingleton<IConsoleWaker>(new FakeConsoleWaker());
            builder.Services.AddSingleton<IRemotePlayClient>(new FakeRemotePlayClient());
            builder.Services.AddSingleton<IPsnClient>(new FakePsnClient());
            builder.Services.AddSingleton<IChiakiInstallationDetector>(new FakeChiakiInstallationDetector(null));

            // Chiaki-ng's settings are read from the test directory, never from the developer's home.
            builder.Services.AddSingleton<IChiakiConfigSource>(provider => new PlayStationHub.Integrations.Chiaki.ChiakiConfigSource(
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PlayStationHub.Integrations.Chiaki.ChiakiConfigSource>>())
            {
                CandidatePaths = [Path.Combine(root, "chiaki", "Chiaki.conf")],
            });
            services?.Invoke(builder.Services);
        });

        await app.StartAsync();
        return new HubTestHost(app, root, ownsDirectory, desktop);
    }

    /// <summary>Creates a client that keeps cookies and appears to connect from <paramref name="remoteAddress"/>.</summary>
    public HubClient CreateClient(IPAddress? remoteAddress = null) =>
        new(Server, remoteAddress ?? IPAddress.Loopback);

    public async ValueTask DisposeAsync()
    {
        string? connectionString;
        using (var scope = App.Services.CreateScope())
        {
            connectionString = scope.ServiceProvider.GetRequiredService<HubDbContext>().Database.GetConnectionString();
        }

        await App.StopAsync();
        await App.DisposeAsync();

        // Only this host's pool: ClearAllPools is process-wide and races with hosts of tests running in parallel.
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(connectionString))
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearPool(connection);
        }
        if (_ownsDirectory)
        {
            Directory.Delete(Root, recursive: true);
        }
    }

    /// <summary>TestServer leaves the remote address empty; tests choose it per client through a header.</summary>
    private sealed class RemoteAddressStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers.TryGetValue(HubClient.RemoteAddressHeader, out var value)
                    && IPAddress.TryParse(value, out var address))
                {
                    context.Connection.RemoteIpAddress = address;
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
