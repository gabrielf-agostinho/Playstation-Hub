using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class PsnAccountRepository(HubDbContext dbContext) : IPsnAccountRepository
{
    public Task<PsnAccount?> FindAsync(CancellationToken cancellationToken) =>
        dbContext.PsnAccounts.SingleOrDefaultAsync(a => a.Id == PsnAccount.SingletonId, cancellationToken);

    public void Add(PsnAccount account) => dbContext.PsnAccounts.Add(account);

    public void Remove(PsnAccount account) => dbContext.PsnAccounts.Remove(account);
}
