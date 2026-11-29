using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Infrastructure.Paths;

namespace PlayStationHub.Api.Hosting;

/// <summary>
/// Control lines written to stdout for the desktop shell. Human-readable logs go to stderr in desktop mode,
/// so stdout carries only these lines.
/// </summary>
internal static class DesktopReadySignal
{
    public const string LogsPrefix = "PSHUB_LOGS ";
    public const string ReadyPrefix = "PSHUB_READY ";

    public static void AnnouncePaths(HubPaths paths) => WriteLine(LogsPrefix + paths.Logs);

    public static void Register(WebApplication app, HostSettings settings)
    {
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
            var desktopAddress = addresses
                .Select(address => new Uri(address))
                .FirstOrDefault(uri => uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback && uri.Port != settings.Port)
                ?? throw new InvalidOperationException("The desktop loopback endpoint is not listening.");

            WriteLine(ReadyPrefix + desktopAddress.GetLeftPart(UriPartial.Authority) + "/");
        });
    }

    private static void WriteLine(string line)
    {
        Console.Out.WriteLine(line);
        Console.Out.Flush();
    }
}
