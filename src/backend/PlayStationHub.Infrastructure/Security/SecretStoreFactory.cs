using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Infrastructure.Paths;

namespace PlayStationHub.Infrastructure.Security;

/// <summary>
/// Picks the operating-system vault when it works, otherwise the encrypted-file fallback. Setting
/// <c>Secrets:Store</c> (environment variable <c>Secrets__Store</c>) to <c>file</c> forces the fallback, e.g. on a server.
/// </summary>
internal static class SecretStoreFactory
{
    public const string ConfigurationKey = "Secrets:Store";

    /// <param name="configuredStore">The value of <see cref="ConfigurationKey"/>, if set.</param>
    public static ISecretStore Create(string? configuredStore, HubPaths paths, ISecretProtector protector, ILogger logger)
    {
        var file = Path.Combine(paths.Data, "secrets.json");
        if (string.Equals(configuredStore, "file", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("Secrets are kept in an encrypted file, as configured");
            return new EncryptedFileSecretStore(file, protector, "escolhido na configuração");
        }

        if (LibSecretStore.TryCreate(out var reason) is { } vault)
        {
            logger.LogInformation("Secrets are kept in the operating system's vault (Secret Service)");
            return vault;
        }

        logger.LogWarning("Operating system vault unavailable ({Reason}); secrets are kept in an encrypted file instead", reason);
        return new EncryptedFileSecretStore(file, protector, $"cofre do sistema indisponível: {reason}");
    }
}
