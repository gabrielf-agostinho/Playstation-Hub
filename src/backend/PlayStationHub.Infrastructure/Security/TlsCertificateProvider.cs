using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging;

namespace PlayStationHub.Infrastructure.Security;

/// <summary>
/// Provides a self-signed certificate for HTTPS on the local network. Browsers will warn about it until
/// the user trusts it; it still encrypts traffic between devices and the hub.
/// </summary>
public static class TlsCertificateProvider
{
    private const string FileName = "hub-tls.pfx";
    private static readonly TimeSpan Validity = TimeSpan.FromDays(397);
    private static readonly TimeSpan RenewalWindow = TimeSpan.FromDays(30);

    public static X509Certificate2 GetOrCreate(string certificatesDirectory, TimeProvider timeProvider, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        var path = Path.Combine(certificatesDirectory, FileName);
        var now = timeProvider.GetUtcNow();

        if (File.Exists(path))
        {
            var existing = X509CertificateLoader.LoadPkcs12FromFile(path, password: null);
            if (existing.NotAfter.ToUniversalTime() - now.UtcDateTime > RenewalWindow)
            {
                return existing;
            }

            logger.LogInformation("TLS certificate expires at {NotAfter}; generating a new one", existing.NotAfter);
            existing.Dispose();
        }

        var certificate = Create(now);
        Directory.CreateDirectory(certificatesDirectory);
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pkcs12));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        logger.LogInformation("Generated self-signed TLS certificate {Thumbprint} at {Path}", certificate.Thumbprint, path);
        return certificate;
    }

    internal static X509Certificate2 Create(DateTimeOffset now)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=PlayStation Hub", key, HashAlgorithmName.SHA256);

        var subjectAlternativeNames = new SubjectAlternativeNameBuilder();
        subjectAlternativeNames.AddDnsName("localhost");
        subjectAlternativeNames.AddDnsName(Environment.MachineName);
        subjectAlternativeNames.AddDnsName($"{Environment.MachineName}.local");
        foreach (var address in GetLocalAddresses())
        {
            subjectAlternativeNames.AddIpAddress(address);
        }

        request.CertificateExtensions.Add(subjectAlternativeNames.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        return request.CreateSelfSigned(now.AddMinutes(-5), now.Add(Validity));
    }

    private static IEnumerable<IPAddress> GetLocalAddresses()
    {
        yield return IPAddress.Loopback;
        yield return IPAddress.IPv6Loopback;

        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up
                || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (var unicast in networkInterface.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily == AddressFamily.InterNetwork
                    || (unicast.Address.AddressFamily == AddressFamily.InterNetworkV6 && !unicast.Address.IsIPv6LinkLocal))
                {
                    yield return unicast.Address;
                }
            }
        }
    }
}
