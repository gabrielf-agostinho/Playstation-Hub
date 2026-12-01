using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Application.Abstractions;

public interface IPsnAccountRepository
{
    Task<PsnAccount?> FindAsync(CancellationToken cancellationToken);

    void Add(PsnAccount account);

    void Remove(PsnAccount account);
}
