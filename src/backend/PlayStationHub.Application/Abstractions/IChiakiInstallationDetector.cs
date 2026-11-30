namespace PlayStationHub.Application.Abstractions;

public enum ChiakiInstallationKind
{
    Native = 0,
    Flatpak = 1,
    AppImage = 2,
}

/// <param name="FileName">What to execute (the binary, or <c>flatpak</c>).</param>
/// <param name="BaseArguments">Arguments that come before Chiaki-ng's own (e.g. <c>run &lt;app id&gt;</c>).</param>
/// <param name="Location">Where it was found, for display.</param>
/// <param name="Version">Null when no trustworthy source tells the version (Chiaki-ng has no --version).</param>
/// <param name="IsCustom">Configured by the user instead of detected.</param>
public sealed record ChiakiInstallation(
    ChiakiInstallationKind Kind,
    string FileName,
    IReadOnlyList<string> BaseArguments,
    string Location,
    string? Version,
    bool IsCustom);

public interface IChiakiInstallationDetector
{
    /// <summary>Returns the installation to use: the custom executable when configured and valid, otherwise the first one detected.</summary>
    Task<ChiakiInstallation?> FindAsync(string? customExecutablePath, CancellationToken cancellationToken);

    /// <summary>Checks a user-provided executable without running it. Returns an error message, or null when acceptable.</summary>
    string? ValidateCustomExecutable(string path);

    /// <summary>Whether the hub's process can open windows (a graphical session is available).</summary>
    bool HasGraphicalSession();
}
