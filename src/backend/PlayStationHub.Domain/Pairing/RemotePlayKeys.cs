using System.Globalization;
using System.Text;

namespace PlayStationHub.Domain.Pairing;

/// <summary>Rules for Remote Play registration keys, as used by the console and by Chiaki-ng.</summary>
public static class RemotePlayKeys
{
    public const int KeySize = 16;

    /// <summary>
    /// The wake-up credential: the registration key holds ASCII hex text (NUL-padded, at most 8 characters)
    /// that is parsed as a 64-bit number and sent in decimal. Returns null when the key does not follow that shape.
    /// </summary>
    public static ulong? WakeCredential(ReadOnlySpan<byte> registKey)
    {
        var length = registKey.IndexOf((byte)0);
        var text = registKey[..(length < 0 ? registKey.Length : length)];
        if (text.Length is 0 or > 8)
        {
            return null;
        }

        return ulong.TryParse(Encoding.ASCII.GetString(text), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var credential)
            ? credential
            : null;
    }
}
