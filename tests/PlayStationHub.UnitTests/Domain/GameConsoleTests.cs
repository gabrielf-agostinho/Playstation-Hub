using PlayStationHub.Domain.Common;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.UnitTests.Domain;

public sealed class GameConsoleTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Register_normalizes_identifiers_and_records_time()
    {
        var console = GameConsole.Register("  PS5 da sala ", " 192.168.0.10 ", "aa-bb-cc-dd-ee-f0", "1a2b3c4d5e6f", Now);

        Assert.NotEqual(Guid.Empty, console.Id);
        Assert.Equal("PS5 da sala", console.Name);
        Assert.Equal("192.168.0.10", console.IpAddress);
        Assert.Equal("AA:BB:CC:DD:EE:F0", console.MacAddress);
        Assert.Equal("1A2B3C4D5E6F", console.HostId);
        Assert.Equal(Now, console.CreatedAt);
        Assert.Equal(Now, console.UpdatedAt);
    }

    [Fact]
    public void Optional_identifiers_may_be_blank()
    {
        var console = GameConsole.Register("PS5", "10.0.0.5", "  ", null, Now);

        Assert.Null(console.MacAddress);
        Assert.Null(console.HostId);
    }

    [Fact]
    public void Update_keeps_creation_time()
    {
        var console = GameConsole.Register("PS5", "10.0.0.5", null, null, Now);

        console.Update("PS5 Pro", "10.0.0.6", null, null, Now.AddHours(1));

        Assert.Equal(Now, console.CreatedAt);
        Assert.Equal(Now.AddHours(1), console.UpdatedAt);
        Assert.Equal("10.0.0.6", console.IpAddress);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345678901234567890123456789012345678901")]
    public void Invalid_name_is_rejected(string name)
    {
        var error = Assert.Throws<DomainValidationException>(() => GameConsole.Register(name, "10.0.0.5", null, null, Now));
        Assert.Equal(nameof(GameConsole.Name), error.Field);
    }

    [Theory]
    [InlineData("")]
    [InlineData("10.1")]
    [InlineData("3232235777")]
    [InlineData("256.1.1.1")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("ps5.local")]
    public void Invalid_ip_address_is_rejected(string ipAddress)
    {
        var error = Assert.Throws<DomainValidationException>(() => ConsoleIdentifiers.NormalizeIpAddress(ipAddress));
        Assert.Equal(nameof(GameConsole.IpAddress), error.Field);
    }

    [Theory]
    [InlineData("001a2b3c4d5e", "00:1A:2B:3C:4D:5E")]
    [InlineData("00:1a:2b:3c:4d:5e", "00:1A:2B:3C:4D:5E")]
    [InlineData("00-1A-2B-3C-4D-5E", "00:1A:2B:3C:4D:5E")]
    public void Mac_address_is_normalized(string input, string expected) =>
        Assert.Equal(expected, ConsoleIdentifiers.NormalizeMacAddress(input));

    [Theory]
    [InlineData("00:1A:2B:3C:4D")]
    [InlineData("00:1A-2B:3C:4D:5E")]
    [InlineData("00:1A:2B:3C:4D:5G")]
    [InlineData("0:01A:2B:3C:4D:5E")]
    [InlineData("00:00:00:00:00:00")]
    [InlineData("FF:FF:FF:FF:FF:FF")]
    [InlineData("01:00:5E:00:00:01")]
    public void Invalid_mac_address_is_rejected(string macAddress)
    {
        var error = Assert.Throws<DomainValidationException>(() => ConsoleIdentifiers.NormalizeMacAddress(macAddress));
        Assert.Equal(nameof(GameConsole.MacAddress), error.Field);
    }

    [Theory]
    [InlineData("1A2B3C4D5E")]
    [InlineData("1A2B3C4D5E6F7")]
    [InlineData("1A2B3C4D5E6G")]
    public void Invalid_host_id_is_rejected(string hostId)
    {
        var error = Assert.Throws<DomainValidationException>(() => ConsoleIdentifiers.NormalizeHostId(hostId));
        Assert.Equal(nameof(GameConsole.HostId), error.Field);
    }
}
