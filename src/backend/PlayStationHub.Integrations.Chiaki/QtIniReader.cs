using System.Globalization;
using System.Text;

namespace PlayStationHub.Integrations.Chiaki;

/// <summary>
/// Reads the subset of Qt's QSettings INI format that Chiaki-ng writes: sections, keys with "\" group
/// separators, quoted and escaped values, and <c>@ByteArray(...)</c> values. Follows the escaping rules of
/// QSettingsPrivate::iniEscapedString / iniUnescapedStringList.
/// </summary>
internal static class QtIniReader
{
    private const string ByteArrayPrefix = "@ByteArray(";

    /// <summary>Returns every value keyed as "section/key" (keys of the [General] section have no prefix).</summary>
    public static Dictionary<string, string> Read(string content)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var section = string.Empty;
        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r').Trim();
            if (line.Length == 0 || line[0] is ';' or '#')
            {
                continue;
            }

            if (line[0] == '[' && line[^1] == ']')
            {
                var name = UnescapeKey(line[1..^1]);
                section = name.Equals("General", StringComparison.OrdinalIgnoreCase) ? string.Empty : name;
                continue;
            }

            var equals = line.IndexOf('=', StringComparison.Ordinal);
            if (equals <= 0)
            {
                continue;
            }

            // Inside a section Qt writes groups with "\"; QSettings exposes them with "/".
            var key = UnescapeKey(line[..equals].Trim()).Replace('\\', '/');
            values[section.Length == 0 ? key : $"{section}/{key}"] = UnescapeValue(line[(equals + 1)..].Trim());
        }

        return values;
    }

    /// <summary>Converts a raw value to bytes when it is a <c>@ByteArray(...)</c>; otherwise null.</summary>
    public static byte[]? AsByteArray(string value)
    {
        if (!value.StartsWith(ByteArrayPrefix, StringComparison.Ordinal) || !value.EndsWith(')'))
        {
            return null;
        }

        var body = value[ByteArrayPrefix.Length..^1];
        var bytes = new byte[body.Length];
        for (var i = 0; i < body.Length; i++)
        {
            // Qt writes the bytes as a Latin-1 string: Qt 5 escapes non-ASCII bytes, Qt 6 writes them as UTF-8 text.
            if (body[i] > 0xFF)
            {
                return null;
            }

            bytes[i] = (byte)body[i];
        }

        return bytes;
    }

    /// <summary>Keys percent-encode characters outside a safe set.</summary>
    private static string UnescapeKey(string key) => key.Contains('%', StringComparison.Ordinal) ? Uri.UnescapeDataString(key) : key;

    private static string UnescapeValue(string raw)
    {
        var result = new StringBuilder(raw.Length);
        var inQuotes = false;
        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];
            switch (ch)
            {
                case '"':
                    inQuotes = !inQuotes;
                    break;
                case ';' when !inQuotes:
                    // Start of a trailing comment.
                    return result.ToString().TrimEnd();
                case '\\' when i + 1 < raw.Length:
                    i = ReadEscape(raw, i + 1, result);
                    break;
                default:
                    result.Append(ch);
                    break;
            }
        }

        return result.ToString();
    }

    /// <summary>Appends the escape starting at <paramref name="start"/> and returns the index of its last character.</summary>
    private static int ReadEscape(string raw, int start, StringBuilder result)
    {
        var ch = raw[start];
        switch (ch)
        {
            case 'a': result.Append('\a'); return start;
            case 'b': result.Append('\b'); return start;
            case 'f': result.Append('\f'); return start;
            case 'n': result.Append('\n'); return start;
            case 'r': result.Append('\r'); return start;
            case 't': result.Append('\t'); return start;
            case 'v': result.Append('\v'); return start;
            case 'x':
            {
                var end = start + 1;
                while (end < raw.Length && end - start <= 4 && char.IsAsciiHexDigit(raw[end]))
                {
                    end++;
                }

                if (end == start + 1)
                {
                    result.Append('x');
                    return start;
                }

                result.Append((char)int.Parse(raw.AsSpan(start + 1, end - start - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                return end - 1;
            }

            case >= '0' and <= '7':
            {
                var end = start;
                while (end < raw.Length && end - start < 3 && raw[end] is >= '0' and <= '7')
                {
                    end++;
                }

                var value = 0;
                for (var i = start; i < end; i++)
                {
                    value = (value * 8) + (raw[i] - '0');
                }

                result.Append((char)value);
                return end - 1;
            }

            default:
                // \\, \", \', \? and unknown escapes all stand for the character itself.
                result.Append(ch);
                return start;
        }
    }
}
