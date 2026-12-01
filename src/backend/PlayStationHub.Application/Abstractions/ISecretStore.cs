namespace PlayStationHub.Application.Abstractions;

public enum SecretStoreKind
{
    /// <summary>The operating system's credential vault (Secret Service on Linux).</summary>
    OperatingSystemVault = 0,

    /// <summary>Fallback: a file in the hub's data directory, encrypted with the hub's data-protection keys.</summary>
    EncryptedFile = 1,
}

/// <summary>Stores credentials such as PSN tokens. Values must never be logged.</summary>
public interface ISecretStore
{
    SecretStoreKind Kind { get; }

    /// <summary>Human-readable description of where secrets are kept, and why a fallback is in use.</summary>
    string Description { get; }

    Task<string?> GetAsync(string key, CancellationToken cancellationToken);

    Task SetAsync(string key, string secret, CancellationToken cancellationToken);

    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
