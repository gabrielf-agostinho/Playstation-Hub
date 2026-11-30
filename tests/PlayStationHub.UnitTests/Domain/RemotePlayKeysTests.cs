using System.Text;
using PlayStationHub.Domain.Pairing;

namespace PlayStationHub.UnitTests.Domain;

public sealed class RemotePlayKeysTests
{
    [Theory]
    [InlineData("a1b2c3d4", 0xA1B2C3D4UL)]
    [InlineData("1", 1UL)]
    [InlineData("ffffffff", 0xFFFFFFFFUL)]
    public void Wake_credential_is_the_hex_text_of_the_regist_key(string text, ulong expected)
    {
        var key = new byte[RemotePlayKeys.KeySize];
        Encoding.ASCII.GetBytes(text).CopyTo(key, 0);

        Assert.Equal(expected, RemotePlayKeys.WakeCredential(key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a1b2c3d4e")]
    [InlineData("zzzz")]
    public void Keys_without_a_valid_credential_are_rejected(string text)
    {
        var key = new byte[RemotePlayKeys.KeySize];
        Encoding.ASCII.GetBytes(text).CopyTo(key, 0);

        Assert.Null(RemotePlayKeys.WakeCredential(key));
    }
}
