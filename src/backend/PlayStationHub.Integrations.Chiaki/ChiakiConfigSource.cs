using System.Globalization;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Chiaki;

/// <summary>
/// Reads Chiaki-ng's QSettings file (organization and application "Chiaki"), whose "registered_hosts"
/// array holds the consoles paired in Chiaki-ng. See docs/console-protocol.md.
/// </summary>
internal sealed class ChiakiConfigSource(ILogger<ChiakiConfigSource> logger) : IChiakiConfigSource
{
    private const string HostsArray = "registered_hosts";
    private const int MaxHosts = 64;

    /// <summary>Overridable in tests; by default the native and Flatpak locations of Chiaki-ng's settings.</summary>
    internal IReadOnlyList<string> CandidatePaths { get; init; } = DefaultPaths();

    public async Task<ChiakiConfig?> ReadLocalAsync(CancellationToken cancellationToken, ChiakiInstallationKind? installation = null)
    {
        var flatpakFirst = installation == ChiakiInstallationKind.Flatpak;
        var paths = CandidatePaths.OrderBy(p => p.Contains("/.var/app/", StringComparison.Ordinal) == flatpakFirst ? 0 : 1);
        foreach (var path in paths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            logger.LogInformation("Reading Chiaki-ng configuration from {Path}", path);
            string content;
            try
            {
                content = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException exception)
            {
                throw new ChiakiConfigFormatException($"Não foi possível ler {path}: {exception.Message}", exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                throw new ChiakiConfigFormatException($"Sem permissão para ler {path}.", exception);
            }

            return Parse(content) with { Location = path };
        }

        return null;
    }

    public ChiakiConfig Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var values = QtIniReader.Read(content);
        if (!values.TryGetValue($"{HostsArray}/size", out var sizeText))
        {
            // A Chiaki-ng file always has settings; it just may not have paired consoles yet.
            if (values.Count == 0)
            {
                throw new ChiakiConfigFormatException("O arquivo não parece ser uma configuração do Chiaki-ng.");
            }

            return new ChiakiConfig(null, []);
        }

        if (!int.TryParse(sizeText, NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size > MaxHosts)
        {
            throw new ChiakiConfigFormatException("A lista de consoles registrados do Chiaki-ng é inválida.");
        }

        var hosts = new List<ChiakiRegisteredHost>(size);
        for (var index = 1; index <= size; index++)
        {
            string? Value(string key) => values.GetValueOrDefault($"{HostsArray}/{index}/{key}");

            var mac = Value("server_mac") is { } macValue ? QtIniReader.AsByteArray(macValue) : null;
            hosts.Add(new ChiakiRegisteredHost(
                Value("server_nickname"),
                mac is { Length: 6 } ? string.Join(':', mac.Select(b => b.ToString("X2", CultureInfo.InvariantCulture))) : null,
                int.TryParse(Value("target"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var target) ? target : 0,
                Value("rp_regist_key") is { } registKey ? QtIniReader.AsByteArray(registKey) : null,
                Value("rp_key") is { } rpKey ? QtIniReader.AsByteArray(rpKey) : null,
                uint.TryParse(Value("rp_key_type"), NumberStyles.None, CultureInfo.InvariantCulture, out var keyType) ? keyType : 0));
        }

        return new ChiakiConfig(null, hosts);
    }

    private static List<string> DefaultPaths()
    {
        var configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } xdg
            ? xdg
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        // On Windows QSettings uses the registry, which is not supported yet (phase 8).
        return
        [
            Path.Combine(configHome, "Chiaki", "Chiaki.conf"),
            Path.Combine(home, ".var", "app", "io.github.streetpea.Chiaki4deck", "config", "Chiaki", "Chiaki.conf"),
        ];
    }
}
