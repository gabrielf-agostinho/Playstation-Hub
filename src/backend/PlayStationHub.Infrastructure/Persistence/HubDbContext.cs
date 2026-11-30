using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.History;
using PlayStationHub.Domain.Monitoring;
using PlayStationHub.Domain.Preferences;
using PlayStationHub.Domain.Security;

namespace PlayStationHub.Infrastructure.Persistence;

public sealed class HubDbContext(DbContextOptions<HubDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<UserPreferences> UserPreferences => Set<UserPreferences>();

    public DbSet<AdministratorCredential> AdministratorCredentials => Set<AdministratorCredential>();

    public DbSet<GameConsole> Consoles => Set<GameConsole>();

    public DbSet<MonitoringSettings> MonitoringSettings => Set<MonitoringSettings>();

    public DbSet<ConnectionEvent> ConnectionEvents => Set<ConnectionEvent>();

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HubDbContext).Assembly);
    }
}
