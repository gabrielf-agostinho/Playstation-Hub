namespace PlayStationHub.Application.Abstractions;

/// <summary>A console registered (paired) in Chiaki-ng. Keys are kept only in memory, never logged or returned.</summary>
/// <param name="MacAddress">Normalized as <c>AA:BB:CC:DD:EE:FF</c>; Chiaki-ng uses the console's discovery host-id as its MAC.</param>
/// <param name="Target">Chiaki-ng's <c>ChiakiTarget</c>; PS5 values start at 1 000 000.</param>
public sealed record ChiakiRegisteredHost(
    string? Nickname,
    string? MacAddress,
    int Target,
    byte[]? RegistKey,
    byte[]? RpKey,
    uint RpKeyType)
{
    public const int Ps5TargetStart = 1_000_000;

    public bool IsPs5 => Target >= Ps5TargetStart;
}

/// <param name="Location">Where the configuration was read from, for display; null for uploaded content.</param>
public sealed record ChiakiConfig(string? Location, IReadOnlyList<ChiakiRegisteredHost> Hosts);

public sealed class ChiakiConfigFormatException : Exception
{
    public ChiakiConfigFormatException()
    {
    }

    public ChiakiConfigFormatException(string message)
        : base(message)
    {
    }

    public ChiakiConfigFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public interface IChiakiConfigSource
{
    /// <summary>
    /// Reads Chiaki-ng's configuration on the hub's own computer; null when none is found. Flatpak and the other
    /// installations keep separate files, so the one of <paramref name="installation"/> is tried first.
    /// </summary>
    /// <exception cref="ChiakiConfigFormatException">The file exists but cannot be understood.</exception>
    Task<ChiakiConfig?> ReadLocalAsync(CancellationToken cancellationToken, ChiakiInstallationKind? installation = null);

    /// <exception cref="ChiakiConfigFormatException">The content is not a Chiaki-ng configuration.</exception>
    ChiakiConfig Parse(string content);
}
