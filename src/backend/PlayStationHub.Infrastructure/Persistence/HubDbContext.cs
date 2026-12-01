using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.Games;
using PlayStationHub.Domain.History;
using PlayStationHub.Domain.Monitoring;
using PlayStationHub.Domain.Preferences;
using PlayStationHub.Domain.Psn;
using PlayStationHub.Domain.RemotePlay;
using PlayStationHub.Domain.Trophies;
using PlayStationHub.Domain.Security;

namespace PlayStationHub.Infrastructure.Persistence;

public sealed class HubDbContext(DbContextOptions<HubDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<UserPreferences> UserPreferences => Set<UserPreferences>();

    public DbSet<AdministratorCredential> AdministratorCredentials => Set<AdministratorCredential>();

    public DbSet<GameConsole> Consoles => Set<GameConsole>();

    public DbSet<MonitoringSettings> MonitoringSettings => Set<MonitoringSettings>();

    public DbSet<ConnectionEvent> ConnectionEvents => Set<ConnectionEvent>();

    public DbSet<RemotePlaySettings> RemotePlaySettings => Set<RemotePlaySettings>();

    public DbSet<RemotePlaySession> RemotePlaySessions => Set<RemotePlaySession>();

    public DbSet<PsnAccount> PsnAccounts => Set<PsnAccount>();

    public DbSet<Game> Games => Set<Game>();

    public DbSet<PlaySession> PlaySessions => Set<PlaySession>();

    public DbSet<TrophyTitle> TrophyTitles => Set<TrophyTitle>();

    public DbSet<Trophy> Trophies => Set<Trophy>();

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HubDbContext).Assembly);
    }
}
