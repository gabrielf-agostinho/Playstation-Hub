using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Infrastructure.Security;

namespace PlayStationHub.UnitTests.Infrastructure;

public sealed class TlsCertificateProviderTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("pshub-tls-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Generated_certificate_is_reused_while_valid()
    {
        using var first = TlsCertificateProvider.GetOrCreate(_directory, TimeProvider.System, NullLogger.Instance);
        using var second = TlsCertificateProvider.GetOrCreate(_directory, TimeProvider.System, NullLogger.Instance);

        Assert.True(first.HasPrivateKey);
        Assert.Equal(first.Thumbprint, second.Thumbprint);
    }

    [Fact]
    public void Certificate_covers_localhost_for_server_authentication()
    {
        using var certificate = TlsCertificateProvider.Create(DateTimeOffset.UtcNow);

        Assert.True(certificate.MatchesHostname("localhost"));
        var usage = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Single();
        Assert.Contains(usage.EnhancedKeyUsages.Cast<System.Security.Cryptography.Oid>(), oid => oid.Value == "1.3.6.1.5.5.7.3.1");
    }

    [Fact]
    public void Private_key_file_is_readable_only_by_owner()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var certificate = TlsCertificateProvider.GetOrCreate(_directory, TimeProvider.System, NullLogger.Instance);

        var mode = File.GetUnixFileMode(Path.Combine(_directory, "hub-tls.pfx"));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
    }
}
