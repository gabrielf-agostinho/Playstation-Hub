using PlayStationHub.Domain.Common;

namespace PlayStationHub.Domain.Security;

/// <summary>
/// The hub is single-user: one administrator credential protects every non-local session.
/// </summary>
public sealed class AdministratorCredential
{
    public const int SingletonId = 1;

    private AdministratorCredential()
    {
        PasswordHash = string.Empty;
        SecurityStamp = string.Empty;
    }

    public int Id { get; private set; }

    public string PasswordHash { get; private set; }

    /// <summary>Changes whenever the password changes, invalidating previously issued sessions.</summary>
    public string SecurityStamp { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static AdministratorCredential Create(string passwordHash, string securityStamp, DateTimeOffset now)
    {
        var credential = new AdministratorCredential { Id = SingletonId, CreatedAt = now };
        credential.ChangePassword(passwordHash, securityStamp, now);
        return credential;
    }

    public void ChangePassword(string passwordHash, string securityStamp, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainValidationException(nameof(PasswordHash), "O hash da senha é obrigatório.");
        }

        if (string.IsNullOrWhiteSpace(securityStamp))
        {
            throw new DomainValidationException(nameof(SecurityStamp), "O carimbo de segurança é obrigatório.");
        }

        PasswordHash = passwordHash;
        SecurityStamp = securityStamp;
        UpdatedAt = now;
    }
}
