using PlayStationHub.Domain.Security;

namespace PlayStationHub.Application.Abstractions;

public interface IAdministratorCredentialRepository
{
    Task<AdministratorCredential?> FindAsync(CancellationToken cancellationToken);

    Task<bool> ExistsAsync(CancellationToken cancellationToken);

    void Add(AdministratorCredential credential);
}
