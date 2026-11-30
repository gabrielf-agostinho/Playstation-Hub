using System.Globalization;
using System.Net;
using System.Text;
using PlayStationHub.Application.Consoles.Discovery;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Integrations.PlayStation.Ddp;

/// <summary>
/// Message formats of the Device Discovery Protocol used by PS5 Remote Play. See docs/console-protocol.md.
/// </summary>
internal static class DdpProtocol
{
    public const int Ps5Port = 9302;
    public const string Ps5ProtocolVersion = "00030010";

    private const int StatusOn = 200;
    private const int StatusStandby = 620;

    public static byte[] SearchRequest { get; } = Encoding.ASCII.GetBytes(
        $"SRCH * HTTP/1.1\ndevice-discovery-protocol-version:{Ps5ProtocolVersion}\n");

    /// <summary>
    /// The wake-up request. Like Chiaki-ng, the credential is written in decimal and the datagram carries
    /// the C string's terminating NUL.
    /// </summary>
    public static byte[] WakeRequest(ulong credential) => Encoding.ASCII.GetBytes(
        "WAKEUP * HTTP/1.1\n" +
        "client-type:vr\n" +
        "auth-type:R\n" +
        "model:w\n" +
        "app-type:r\n" +
        $"user-credential:{credential.ToString(CultureInfo.InvariantCulture)}\n" +
        $"device-discovery-protocol-version:{Ps5ProtocolVersion}\n\0");

    /// <summary>Parses a discovery response, or returns null when the datagram is not one.</summary>
    public static DiscoveredConsole? ParseResponse(ReadOnlySpan<byte> datagram, IPAddress sender)
    {
        var text = Encoding.ASCII.GetString(datagram);
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
        {
            return null;
        }

        // Status line: "HTTP/1.1 200 Ok" or "HTTP/1.1 620 Server Standby".
        var status = lines[0].Split(' ', 3);
        if (status.Length < 2
            || !status[0].StartsWith("HTTP/", StringComparison.Ordinal)
            || !int.TryParse(status[1], NumberStyles.None, CultureInfo.InvariantCulture, out var code))
        {
            return null;
        }

        ConsolePowerState powerState;
        switch (code)
        {
            case StatusOn:
                powerState = ConsolePowerState.On;
                break;
            case StatusStandby:
                powerState = ConsolePowerState.Standby;
                break;
            default:
                return null;
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.AsSpan(1))
        {
            var separator = line.IndexOf(':', StringComparison.Ordinal);
            if (separator > 0)
            {
                fields[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
        }

        return new DiscoveredConsole(
            sender.MapToIPv4().ToString(),
            ValidHostId(fields.GetValueOrDefault("host-id")),
            NonEmpty(fields.GetValueOrDefault("host-name")),
            NonEmpty(fields.GetValueOrDefault("host-type")),
            powerState,
            NonEmpty(fields.GetValueOrDefault("system-version")),
            NonEmpty(fields.GetValueOrDefault("running-app-name")),
            NonEmpty(fields.GetValueOrDefault("running-app-titleid")));
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>A malformed host-id is dropped rather than trusted as an identity.</summary>
    private static string? ValidHostId(string? value) =>
        value is { Length: ConsoleIdentifiers.HostIdLength } && value.All(char.IsAsciiHexDigit) ? value.ToUpperInvariant() : null;
}
