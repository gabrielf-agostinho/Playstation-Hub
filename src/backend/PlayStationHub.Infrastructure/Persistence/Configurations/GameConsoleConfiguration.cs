using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlayStationHub.Domain.Consoles;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class GameConsoleConfiguration : IEntityTypeConfiguration<GameConsole>
{
    public void Configure(EntityTypeBuilder<GameConsole> builder)
    {
        builder.ToTable("Consoles");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(GameConsole.NameMaxLength).IsRequired();
        builder.Property(c => c.IpAddress).HasMaxLength(15).IsRequired();
        builder.Property(c => c.MacAddress).HasMaxLength(17);
        builder.Property(c => c.HostId).HasMaxLength(ConsoleIdentifiers.HostIdLength);
        builder.Property(c => c.Reachability).HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.LastKnownState).HasConversion<string>().HasMaxLength(16);
        builder.Property(c => c.RunningAppName).HasMaxLength(GameConsole.AppNameMaxLength);
        builder.Property(c => c.RunningAppTitleId).HasMaxLength(GameConsole.TitleIdMaxLength);
        builder.Property(c => c.LastActivityName).HasMaxLength(GameConsole.AppNameMaxLength);
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();

        builder.OwnsOne(c => c.Pairing, pairing =>
        {
            pairing.ToTable("ConsolePairings");
            pairing.WithOwner().HasForeignKey("ConsoleId");
            pairing.Property(p => p.Source).HasConversion<string>().HasMaxLength(16);
            pairing.Property(p => p.ProtectedRegistKey).IsRequired();
            pairing.Property(p => p.ProtectedRpKey).IsRequired();
            pairing.Property(p => p.PairedAt).IsRequired();
        });
        builder.Navigation(c => c.Pairing).AutoInclude();

        // The service checks these first to report a field error; the indexes guard against races.
        builder.HasIndex(c => c.IpAddress).IsUnique();
        builder.HasIndex(c => c.HostId).IsUnique();
    }
}
