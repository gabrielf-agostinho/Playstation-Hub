using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Security;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class AdministratorCredentialRepository(HubDbContext dbContext) : IAdministratorCredentialRepository
{
    public Task<AdministratorCredential?> FindAsync(CancellationToken cancellationToken) =>
        dbContext.AdministratorCredentials.SingleOrDefaultAsync(c => c.Id == AdministratorCredential.SingletonId, cancellationToken);

    public Task<bool> ExistsAsync(CancellationToken cancellationToken) =>
        dbContext.AdministratorCredentials.AnyAsync(cancellationToken);

    public void Add(AdministratorCredential credential) => dbContext.AdministratorCredentials.Add(credential);
}
