using Microsoft.EntityFrameworkCore;
using PlayStationHub.Application.Abstractions;
using PlayStationHub.Domain.Preferences;
using PlayStationHub.Domain.Security;

namespace PlayStationHub.Infrastructure.Persistence;

public sealed class HubDbContext(DbContextOptions<HubDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<UserPreferences> UserPreferences => Set<UserPreferences>();

    public DbSet<AdministratorCredential> AdministratorCredentials => Set<AdministratorCredential>();

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HubDbContext).Assembly);
    }
}
