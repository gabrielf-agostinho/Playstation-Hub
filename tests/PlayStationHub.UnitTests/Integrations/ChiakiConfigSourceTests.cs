using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Pairing;
using PlayStationHub.Integrations.Chiaki;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class ChiakiConfigSourceTests
{
    private static readonly ChiakiConfigSource Source = new(NullLogger<ChiakiConfigSource>.Instance);

    [Fact]
    public void Registered_hosts_are_read_from_qt5_settings()
    {
        var config = Source.Parse(ChiakiFixtures.Qt5Config);

        Assert.Equal(2, config.Hosts.Count);
        var ps5 = config.Hosts[0];
        Assert.Equal("PS5-123", ps5.Nickname);
        Assert.Equal("1A:2B:3C:4D:5E:6F", ps5.MacAddress);
        Assert.True(ps5.IsPs5);
        Assert.Equal(ChiakiFixtures.RpKey, ps5.RpKey);
        Assert.Equal(2u, ps5.RpKeyType);
        Assert.Equal(16, ps5.RegistKey!.Length);
        Assert.Equal(0xA1B2C3D4UL, RemotePlayKeys.WakeCredential(ps5.RegistKey));

        var ps4 = config.Hosts[1];
        Assert.Equal("PS4, quarto", ps4.Nickname);
        Assert.False(ps4.IsPs5);
        Assert.Equal("01:02:03:04:05:06", ps4.MacAddress);
    }

    [Fact]
    public void Bytes_written_as_utf8_text_by_qt6_are_read_as_bytes()
    {
        var host = Assert.Single(Source.Parse(ChiakiFixtures.Qt6Config).Hosts);

        Assert.Equal("E9:FF:01:02:03:04", host.MacAddress);
        Assert.Equal("PS5 é", host.Nickname);
        Assert.Equal(ChiakiFixtures.RpKey, host.RpKey);
    }

    [Fact]
    public void Settings_without_paired_consoles_have_no_hosts()
    {
        Assert.Empty(Source.Parse("[General]\nversion=2\n").Hosts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an ini file")]
    [InlineData("[registered_hosts]\nsize=abc\n")]
    [InlineData("[registered_hosts]\nsize=100000\n")]
    public void Content_that_is_not_chiaki_settings_is_rejected(string content) =>
        Assert.Throws<ChiakiConfigFormatException>(() => Source.Parse(content));

    [Fact]
    public void Keys_of_the_wrong_size_are_not_reported_as_keys()
    {
        var config = Source.Parse(ChiakiFixtures.Qt5Config.Replace(@"1\rp_key=@ByteArray(\x1\x2", @"1\rp_key=@ByteArray(\x2", StringComparison.Ordinal));

        Assert.Equal(15, config.Hosts[0].RpKey!.Length);
    }

    [Fact]
    public async Task Local_settings_are_read_from_the_first_existing_location()
    {
        var directory = Directory.CreateTempSubdirectory("pshub-chiaki-").FullName;
        try
        {
            var path = Path.Combine(directory, "Chiaki.conf");
            await File.WriteAllTextAsync(path, ChiakiFixtures.Qt5Config, Encoding.UTF8, TestContext.Current.CancellationToken);
            var source = new ChiakiConfigSource(NullLogger<ChiakiConfigSource>.Instance) { CandidatePaths = [Path.Combine(directory, "missing.conf"), path] };
            var none = new ChiakiConfigSource(NullLogger<ChiakiConfigSource>.Instance) { CandidatePaths = [Path.Combine(directory, "missing.conf")] };

            var config = await source.ReadLocalAsync(TestContext.Current.CancellationToken);

            Assert.Equal(path, config!.Location);
            Assert.Equal(2, config.Hosts.Count);
            Assert.Null(await none.ReadLocalAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
