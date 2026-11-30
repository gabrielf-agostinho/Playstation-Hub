namespace PlayStationHub.UnitTests.Integrations;

/// <summary>
/// Chiaki-ng settings as QSettings writes them. The keys are fake: regist key "a1b2c3d4" NUL-padded,
/// rp key bytes 0x01..0x10, server MAC 1A:2B:3C:4D:5E:6F.
/// </summary>
public static class ChiakiFixtures
{
    /// <summary>Qt 5 style: every non-printable or non-ASCII byte escaped.</summary>
    public const string Qt5Config = """
        [General]
        version=2

        [registered_hosts]
        1\ap_bssid=
        1\ap_key=
        1\ap_name=
        1\ap_ssid=
        1\console_pin=
        1\rp_key=@ByteArray(\x1\x2\x3\x4\x5\x6\a\b\t\n\v\f\r\xe\xf\x10)
        1\rp_key_type=2
        1\rp_regist_key=@ByteArray(a1b2c3d4\0\0\0\0\0\0\0\0)
        1\server_mac=@ByteArray(\x1a+<M^o)
        1\server_nickname=PS5-123
        1\target=1000100
        2\rp_key=@ByteArray(\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0\0)
        2\rp_key_type=0
        2\rp_regist_key=@ByteArray(deadbeef\0\0\0\0\0\0\0\0)
        2\server_mac=@ByteArray(\x1\x2\x3\x4\x5\x6)
        2\server_nickname="PS4, quarto"
        2\target=1000
        size=2
        """;

    /// <summary>Qt 6 style: bytes above 0x7F written as UTF-8 text instead of escapes.</summary>
    public const string Qt6Config = "[registered_hosts]\n1\\rp_key=@ByteArray(\\x1\\x2\\x3\\x4\\x5\\x6\\a\\b\\t\\n\\v\\f\\r\\xe\\xf\\x10)\n1\\rp_key_type=2\n1\\rp_regist_key=@ByteArray(a1b2c3d4\\0\\0\\0\\0\\0\\0\\0\\0)\n1\\server_mac=@ByteArray(éÿ\\x1\\x2\\x3\\x4)\n1\\server_nickname=PS5 é\n1\\target=1000000\nsize=1\n";

    public static readonly byte[] RpKey = [.. Enumerable.Range(1, 16).Select(i => (byte)i)];
}
