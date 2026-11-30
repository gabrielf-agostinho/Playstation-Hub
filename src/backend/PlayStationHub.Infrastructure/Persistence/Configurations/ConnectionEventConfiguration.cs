using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.History;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class ConnectionEventConfiguration : IEntityTypeConfiguration<ConnectionEvent>
{
    /// <summary>SQLite cannot order or compare DateTimeOffset values, so history times are stored as UTC ticks.</summary>
    private static readonly ValueConverter<DateTimeOffset, long> UtcTicks = new(
        value => value.UtcTicks,
        value => new DateTimeOffset(value, TimeSpan.Zero));

    public void Configure(EntityTypeBuilder<ConnectionEvent> builder)
    {
        builder.ToTable("ConnectionEvents");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();
        builder.Property(e => e.OccurredAt).HasConversion(UtcTicks).IsRequired();
        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.State).HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.PreviousState).HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.Reachability).HasConversion<string>().HasMaxLength(16);
        builder.Property(e => e.Detail).HasMaxLength(ConnectionEvent.DetailMaxLength);

        builder.HasOne<GameConsole>().WithMany().HasForeignKey(e => e.ConsoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.ConsoleId, e.OccurredAt });
        builder.HasIndex(e => e.OccurredAt);
    }
}
