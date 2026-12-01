using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.RemotePlay;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class RemotePlaySettingsConfiguration : IEntityTypeConfiguration<RemotePlaySettings>
{
    public void Configure(EntityTypeBuilder<RemotePlaySettings> builder)
    {
        builder.ToTable("RemotePlaySettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.CustomExecutablePath).HasMaxLength(RemotePlaySettings.PathMaxLength);
        builder.Property(s => s.WindowMode).HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.UpdatedAt).IsRequired();
    }
}

internal sealed class RemotePlaySessionConfiguration : IEntityTypeConfiguration<RemotePlaySession>
{
    /// <summary>Sessions are listed newest first; SQLite cannot order DateTimeOffset values, so times are stored as UTC ticks.</summary>
    private static readonly ValueConverter<DateTimeOffset, long> UtcTicks = new(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));

    private static readonly ValueConverter<DateTimeOffset?, long?> NullableUtcTicks = new(
        v => v.HasValue ? v.Value.UtcTicks : null,
        v => v.HasValue ? new DateTimeOffset(v.Value, TimeSpan.Zero) : null);

    public void Configure(EntityTypeBuilder<RemotePlaySession> builder)
    {
        builder.ToTable("RemotePlaySessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.State).HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.Client).HasMaxLength(RemotePlaySession.ClientMaxLength).IsRequired();
        builder.Property(s => s.StartedAt).HasConversion(UtcTicks).IsRequired();
        builder.Property(s => s.EndedAt).HasConversion(NullableUtcTicks);
        builder.Property(s => s.ProcessStartedAt).HasConversion(NullableUtcTicks);
        builder.Property(s => s.Error).HasMaxLength(RemotePlaySession.ErrorMaxLength);
        builder.Ignore(s => s.IsOpen);
        builder.Ignore(s => s.Duration);

        builder.HasOne<GameConsole>().WithMany().HasForeignKey(s => s.ConsoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => s.StartedAt);
        builder.HasIndex(s => s.State);
    }
}
