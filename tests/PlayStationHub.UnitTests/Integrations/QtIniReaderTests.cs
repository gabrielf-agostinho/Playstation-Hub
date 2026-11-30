using PlayStationHub.Integrations.Chiaki;

namespace PlayStationHub.UnitTests.Integrations;

public sealed class QtIniReaderTests
{
    [Theory]
    [InlineData(@"plain", "plain")]
    [InlineData(@"""a, b; c""", "a, b; c")]
    [InlineData(@"value ; comment", "value")]
    [InlineData(@"tab\there", "tab\there")]
    [InlineData(@"quote\""s", "quote\"s")]
    [InlineData(@"back\\slash", @"back\slash")]
    [InlineData(@"\x41\102", "AB")]
    public void Values_are_unescaped_like_qsettings(string raw, string expected) =>
        Assert.Equal(expected, QtIniReader.Read($"[s]\nk={raw}\n")["s/k"]);

    [Fact]
    public void General_section_keys_and_percent_encoded_keys_are_supported()
    {
        var values = QtIniReader.Read("[General]\nversion=2\n[my%20group]\n1\\name=x\n");

        Assert.Equal("2", values["version"]);
        Assert.Equal("x", values["my group/1/name"]);
    }

    [Fact]
    public void Byte_arrays_keep_nul_and_high_bytes()
    {
        var value = QtIniReader.Read("[s]\nk=@ByteArray(a\\0\\xffé)\n")["s/k"];

        Assert.Equal([0x61, 0x00, 0xFF, 0xE9], QtIniReader.AsByteArray(value));
        Assert.Null(QtIniReader.AsByteArray("plain text"));
    }
}
