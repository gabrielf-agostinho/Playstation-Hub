using System.Globalization;
using System.Net;
using System.Net.Sockets;
using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Consoles;

/// <summary>Validation and canonical formatting of the network identifiers of a console.</summary>
public static class ConsoleIdentifiers
{
    public const int HostIdLength = 12;

    public static string NormalizeIpAddress(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainValidationException(nameof(GameConsole.IpAddress), "O endereço IP é obrigatório.");
        }

        // IPAddress.TryParse accepts shorthand such as "10.1" or "3232235777"; require four dotted octets.
        if (!IPAddress.TryParse(trimmed, out var address)
            || address.AddressFamily != AddressFamily.InterNetwork
            || trimmed.Split('.').Length != 4)
        {
            throw new DomainValidationException(nameof(GameConsole.IpAddress), "Informe um endereço IPv4 válido, como 192.168.0.10.");
        }

        var bytes = address.GetAddressBytes();
        if (IPAddress.IsLoopback(address) || bytes[0] == 0 || bytes[0] >= 224 || address.Equals(IPAddress.Broadcast))
        {
            throw new DomainValidationException(nameof(GameConsole.IpAddress), "O endereço IP não pode ser de loopback, multicast, broadcast ou reservado.");
        }

        return address.ToString();
    }

    public static string? NormalizeMacAddress(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return null;
        }

        var hex = trimmed.Replace(":", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        var separatorsValid = trimmed.Length == 12 || (trimmed.Length == 17 && SeparatorsAreConsistent(trimmed));
        if (!separatorsValid || hex.Length != 12 || !IsHex(hex))
        {
            throw new DomainValidationException(nameof(GameConsole.MacAddress), "Informe um endereço MAC válido, como 00:1A:2B:3C:4D:5E.");
        }

        var bytes = Convert.FromHexString(hex);
        if (bytes.All(b => b == 0x00) || bytes.All(b => b == 0xFF) || (bytes[0] & 0x01) != 0)
        {
            throw new DomainValidationException(nameof(GameConsole.MacAddress), "O endereço MAC precisa identificar um único dispositivo.");
        }

        return string.Join(':', bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
    }

    public static string? NormalizeHostId(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return null;
        }

        if (trimmed.Length != HostIdLength || !IsHex(trimmed))
        {
            throw new DomainValidationException(nameof(GameConsole.HostId), $"O identificador do console deve ter {HostIdLength} dígitos hexadecimais.");
        }

        return trimmed.ToUpperInvariant();
    }

    private static bool SeparatorsAreConsistent(string value)
    {
        var separator = value[2];
        if (separator is not (':' or '-'))
        {
            return false;
        }

        for (var i = 2; i < value.Length; i += 3)
        {
            if (value[i] != separator)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsHex(string value) => value.All(char.IsAsciiHexDigit);
}
