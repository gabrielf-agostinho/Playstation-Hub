using PlayStationHub.Application.Common;
using PlayStationHub.Application.Hosting;

namespace PlayStationHub.UnitTests.Application;

public sealed class HostSettingsTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("0.0.0.0", false)]
    [InlineData("192.168.0.10", false)]
    public void IsLoopbackOnly_reflects_listen_address(string address, bool expected)
    {
        Assert.Equal(expected, HostSettings.Create(address, 5280, false).IsLoopbackOnly);
    }

    [Fact]
    public void Create_normalizes_address()
    {
        Assert.Equal("::1", HostSettings.Create(" 0:0:0:0:0:0:0:1 ", 5280, false).ListenAddress);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("")]
    [InlineData("300.1.1.1")]
    public void Create_rejects_invalid_address(string address)
    {
        var exception = Assert.Throws<RequestValidationException>(() => HostSettings.Create(address, 5280, false));
        Assert.Equal(nameof(HostSettings.ListenAddress), exception.Field);
    }

    [Theory]
    [InlineData(80)]
    [InlineData(1023)]
    [InlineData(65536)]
    public void Create_rejects_ports_outside_range(int port)
    {
        var exception = Assert.Throws<RequestValidationException>(() => HostSettings.Create("127.0.0.1", port, false));
        Assert.Equal(nameof(HostSettings.Port), exception.Field);
    }

    [Fact]
    public void Dto_flags_restart_when_saved_differs_from_active()
    {
        var active = HostSettings.Default;
        var saved = HostSettings.Create("0.0.0.0", 5280, true);

        Assert.True(HostSettingsDto.From(saved, active).RestartRequired);
        Assert.False(HostSettingsDto.From(active, active).RestartRequired);
    }
}
