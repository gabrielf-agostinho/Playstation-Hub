using System.Net;
using System.Text;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Integrations.PlayStation.Ddp;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class DdpProtocolTests
{
    private static readonly IPAddress Sender = IPAddress.Parse("192.168.1.40");

    internal const string AwakeResponse =
        "HTTP/1.1 200 Ok\nhost-id:1a2b3c4d5e6f\nhost-type:PS5\nhost-name:PS5-123\nhost-request-port:997\ndevice-discovery-protocol-version:00030010\nsystem-version:09604010\n";

    internal const string StandbyResponse =
        "HTTP/1.1 620 Server Standby\nhost-id:1A2B3C4D5E6F\nhost-type:PS5\nhost-name:PS5-123\nhost-request-port:997\ndevice-discovery-protocol-version:00030010\n";

    [Fact]
    public void Search_request_targets_the_ps5_protocol_version()
    {
        var text = Encoding.ASCII.GetString(DdpProtocol.SearchRequest);

        Assert.Equal("SRCH * HTTP/1.1\ndevice-discovery-protocol-version:00030010\n", text);
        Assert.Equal(9302, DdpProtocol.Ps5Port);
    }

    [Fact]
    public void Wake_request_carries_the_decimal_credential_and_a_terminating_nul()
    {
        var text = Encoding.ASCII.GetString(DdpProtocol.WakeRequest(0xA1B2C3D4));

        Assert.Equal(
            "WAKEUP * HTTP/1.1\nclient-type:vr\nauth-type:R\nmodel:w\napp-type:r\nuser-credential:2712847316\ndevice-discovery-protocol-version:00030010\n\0",
            text);
    }

    [Fact]
    public void Awake_response_is_parsed()
    {
        var console = DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(AwakeResponse), Sender);

        Assert.NotNull(console);
        Assert.Equal("192.168.1.40", console.IpAddress);
        Assert.Equal("1A2B3C4D5E6F", console.HostId);
        Assert.Equal("PS5-123", console.HostName);
        Assert.Equal("PS5", console.HostType);
        Assert.Equal(ConsolePowerState.On, console.PowerState);
        Assert.Equal("09604010", console.SystemVersion);
    }

    [Fact]
    public void Running_title_is_read_when_present()
    {
        var response = AwakeResponse + "running-app-titleid:PPSA01234_00\nrunning-app-name:Astro Bot\n";

        var console = DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(response), Sender);

        Assert.Equal("Astro Bot", console!.RunningAppName);
        Assert.Equal("PPSA01234_00", console.RunningAppTitleId);
        Assert.Null(DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(AwakeResponse), Sender)!.RunningAppName);
    }

    [Fact]
    public void Standby_response_is_parsed_and_missing_fields_stay_null()
    {
        var console = DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(StandbyResponse.Replace("\n", "\r\n", StringComparison.Ordinal)), Sender);

        Assert.Equal(ConsolePowerState.Standby, console!.PowerState);
        Assert.Null(console.SystemVersion);
    }

    [Fact]
    public void Ipv4_mapped_sender_is_reported_as_ipv4()
    {
        var console = DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(AwakeResponse), Sender.MapToIPv6());

        Assert.Equal("192.168.1.40", console!.IpAddress);
    }

    [Theory]
    [InlineData("1A2B3C")]
    [InlineData("ZZZZZZZZZZZZ")]
    [InlineData("")]
    public void Malformed_host_id_is_not_trusted(string hostId)
    {
        var response = AwakeResponse.Replace("host-id:1a2b3c4d5e6f", $"host-id:{hostId}", StringComparison.Ordinal);

        Assert.Null(DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(response), Sender)!.HostId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("SRCH * HTTP/1.1\ndevice-discovery-protocol-version:00030010\n")]
    [InlineData("HTTP/1.1 404 Not Found\nhost-id:1A2B3C4D5E6F\n")]
    [InlineData("HTTP/1.1 abc\n")]
    [InlineData("garbage")]
    public void Datagrams_that_are_not_responses_are_ignored(string datagram) =>
        Assert.Null(DdpProtocol.ParseResponse(Encoding.ASCII.GetBytes(datagram), Sender));

    [Theory]
    [InlineData("192.168.1.7", 24, "192.168.1.255")]
    [InlineData("10.0.5.9", 16, "10.0.255.255")]
    [InlineData("172.17.0.1", 16, "172.17.255.255")]
    [InlineData("192.168.1.130", 25, "192.168.1.255")]
    public void Broadcast_address_is_computed_from_the_prefix(string address, int prefix, string expected) =>
        Assert.Equal(IPAddress.Parse(expected), UdpConsoleNetwork.Broadcast(IPAddress.Parse(address), prefix));
}
