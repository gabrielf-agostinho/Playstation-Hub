using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Preferences;

namespace PlayStationHub.Infrastructure.Persistence.Repositories;

internal sealed class UserPreferencesRepository(HubDbContext dbContext) : IUserPreferencesRepository
{
    public Task<UserPreferences?> FindAsync(CancellationToken cancellationToken) =>
        dbContext.UserPreferences.SingleOrDefaultAsync(p => p.Id == UserPreferences.SingletonId, cancellationToken);

    public void Add(UserPreferences preferences) => dbContext.UserPreferences.Add(preferences);
}
