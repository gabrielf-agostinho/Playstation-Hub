using PlayStationHub.Domain.Preferences;

namespace PlayStationHub.Application.Abstractions;

public interface IUserPreferencesRepository
{
    Task<UserPreferences?> FindAsync(CancellationToken cancellationToken);

    void Add(UserPreferences preferences);
}
