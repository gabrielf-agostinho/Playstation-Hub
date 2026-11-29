using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.Security;

namespace PlayStationHub.Application.Security;

public sealed class AdministratorAccountService(
    IAdministratorCredentialRepository repository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider,
    ILogger<AdministratorAccountService> logger)
{
    public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken) =>
        repository.ExistsAsync(cancellationToken);

    /// <returns>The security stamp of the new credential, to be embedded in the session.</returns>
    public async Task<string> ConfigureAsync(string password, CancellationToken cancellationToken)
    {
        PasswordPolicy.EnsureValid(password, "password");

        if (await repository.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new RequestValidationException("password", "A senha de administrador já foi configurada.");
        }

        var credential = AdministratorCredential.Create(passwordHasher.Hash(password), NewSecurityStamp(), timeProvider.GetUtcNow());
        repository.Add(credential);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Administrator credential configured");
        return credential.SecurityStamp;
    }

    /// <returns>The current security stamp when the password matches; otherwise null.</returns>
    public async Task<string?> VerifyPasswordAsync(string password, CancellationToken cancellationToken)
    {
        var credential = await repository.FindAsync(cancellationToken).ConfigureAwait(false);
        if (credential is null || string.IsNullOrEmpty(password) || password.Length > PasswordPolicy.MaximumLength)
        {
            return null;
        }

        return passwordHasher.Verify(password, credential.PasswordHash) ? credential.SecurityStamp : null;
    }

    public async Task<string> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var credential = await repository.FindAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new RequestValidationException("currentPassword", "Nenhuma senha de administrador foi configurada.");

        if (string.IsNullOrEmpty(currentPassword) || !passwordHasher.Verify(currentPassword, credential.PasswordHash))
        {
            throw new RequestValidationException("currentPassword", "A senha atual está incorreta.");
        }

        PasswordPolicy.EnsureValid(newPassword, "newPassword");

        credential.ChangePassword(passwordHasher.Hash(newPassword), NewSecurityStamp(), timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Administrator password changed; existing sessions were invalidated");
        return credential.SecurityStamp;
    }

    public async Task<string?> GetSecurityStampAsync(CancellationToken cancellationToken)
    {
        var credential = await repository.FindAsync(cancellationToken).ConfigureAwait(false);
        return credential?.SecurityStamp;
    }

    private static string NewSecurityStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
