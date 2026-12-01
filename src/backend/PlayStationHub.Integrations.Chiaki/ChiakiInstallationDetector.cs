using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Integrations.Chiaki;

/// <summary>Finds Chiaki-ng installations. See docs/remote-play-chiaki.md for the supported forms.</summary>
internal sealed partial class ChiakiInstallationDetector(IProcessRunner processes, ILogger<ChiakiInstallationDetector> logger) : IChiakiInstallationDetector
{
    public const string FlatpakAppId = "io.github.streetpea.Chiaki4deck";
    private const string NativeExecutable = "chiaki";
    private static readonly TimeSpan HelperTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Directories searched for the native executable besides PATH; overridable in tests.</summary>
    internal IReadOnlyList<string> ExtraDirectories { get; init; } = ["/usr/bin", "/usr/local/bin", "/opt/chiaki-ng/bin", "/app/bin"];

    internal Func<string, string?> GetEnvironmentVariable { get; init; } = Environment.GetEnvironmentVariable;

    public async Task<ChiakiInstallation?> FindAsync(string? customExecutablePath, CancellationToken cancellationToken)
    {
        if (customExecutablePath is not null)
        {
            if (ValidateCustomExecutable(customExecutablePath) is { } error)
            {
                logger.LogWarning("Configured Chiaki-ng executable {Path} is not usable: {Error}", customExecutablePath, error);
                return null;
            }

            var isAppImage = customExecutablePath.Contains(".AppImage", StringComparison.OrdinalIgnoreCase);
            return new ChiakiInstallation(
                isAppImage ? ChiakiInstallationKind.AppImage : ChiakiInstallationKind.Native,
                customExecutablePath,
                [],
                customExecutablePath,
                isAppImage ? VersionFromFileName(Path.GetFileName(customExecutablePath)) : null,
                IsCustom: true);
        }

        if (FindNative() is { } native)
        {
            return new ChiakiInstallation(ChiakiInstallationKind.Native, native, [], native, null, IsCustom: false);
        }

        return await FindFlatpakAsync(cancellationToken).ConfigureAwait(false);
    }

    public string? ValidateCustomExecutable(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            return "Informe o caminho completo do executável.";
        }

        if (Directory.Exists(path))
        {
            return "O caminho aponta para uma pasta, não para o executável.";
        }

        if (!File.Exists(path))
        {
            return "Arquivo não encontrado.";
        }

        // Checked without running it: executing an arbitrary path received over the API would be remote code execution.
        if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) == 0)
        {
            return "O arquivo não tem permissão de execução. Use chmod +x no arquivo.";
        }

        return null;
    }

    public bool HasGraphicalSession() =>
        !string.IsNullOrEmpty(GetEnvironmentVariable("WAYLAND_DISPLAY")) || !string.IsNullOrEmpty(GetEnvironmentVariable("DISPLAY"));

    internal static string? VersionFromFileName(string fileName) =>
        VersionPattern().Match(fileName) is { Success: true } match ? match.Value : null;

    private string? FindNative()
    {
        var path = GetEnvironmentVariable("PATH") ?? string.Empty;
        var directories = path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Concat(ExtraDirectories).Distinct();
        foreach (var directory in directories)
        {
            var candidate = Path.Combine(directory, NativeExecutable);
            if (File.Exists(candidate) && ValidateCustomExecutable(candidate) is null)
            {
                return candidate;
            }
        }

        return null;
    }

    private async Task<ChiakiInstallation?> FindFlatpakAsync(CancellationToken cancellationToken)
    {
        var info = await processes.RunAsync("flatpak", ["info", FlatpakAppId], HelperTimeout, cancellationToken).ConfigureAwait(false);
        if (info is not { ExitCode: 0 })
        {
            return null;
        }

        var version = FlatpakVersionPattern().Match(info.Output) is { Success: true } match ? match.Groups[1].Value : null;
        return new ChiakiInstallation(ChiakiInstallationKind.Flatpak, "flatpak", ["run", FlatpakAppId], $"Flatpak ({FlatpakAppId})", version, IsCustom: false);
    }

    [GeneratedRegex(@"\d+\.\d+(\.\d+)?")]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"^\s*Version:\s*(\S+)", RegexOptions.Multiline)]
    private static partial Regex FlatpakVersionPattern();
}
