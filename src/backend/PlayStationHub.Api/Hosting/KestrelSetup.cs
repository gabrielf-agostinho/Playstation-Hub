using System.Net;
using PlayStationHub.Application.Hosting;
using PlayStationHub.Infrastructure.Paths;
using PlayStationHub.Infrastructure.Security;

namespace PlayStationHub.Api.Hosting;

internal static class KestrelSetup
{
    public static void ConfigureEndpoints(
        this WebApplicationBuilder builder,
        HostSettings settings,
        HubPaths paths,
        bool desktopMode,
        ILogger logger)
    {
        var certificate = settings.UseHttps
            ? TlsCertificateProvider.GetOrCreate(paths.Certificates, TimeProvider.System, logger)
            : null;

        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;

            foreach (var address in GetBindAddresses(settings.ParsedListenAddress))
            {
                kestrel.Listen(address, settings.Port, listen =>
                {
                    if (certificate is not null)
                    {
                        listen.UseHttps(certificate);
                    }
                });
            }

            // The desktop webview gets its own plain-HTTP loopback endpoint on an ephemeral port: it never
            // leaves the machine, and it keeps working when the network endpoint uses a self-signed certificate.
            if (desktopMode)
            {
                kestrel.Listen(IPAddress.Loopback, 0);
            }
        });
    }

    private static IEnumerable<IPAddress> GetBindAddresses(IPAddress configured)
    {
        yield return configured;

        var coversLoopback = IPAddress.IsLoopback(configured)
            || configured.Equals(IPAddress.Any)
            || configured.Equals(IPAddress.IPv6Any);
        if (!coversLoopback)
        {
            yield return IPAddress.Loopback;
        }
    }
}
