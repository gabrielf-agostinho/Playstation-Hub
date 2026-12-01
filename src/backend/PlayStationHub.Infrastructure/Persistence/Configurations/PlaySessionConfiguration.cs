using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlayStationHub.Domain.Consoles;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class PlaySessionConfiguration : IEntityTypeConfiguration<PlaySession>
{
    private static readonly ValueConverter<DateTimeOffset?, long?> NullableUtcTicks = new(
        v => v.HasValue ? v.Value.UtcTicks : null,
        v => v.HasValue ? new DateTimeOffset(v.Value, TimeSpan.Zero) : null);

    public void Configure(EntityTypeBuilder<PlaySession> builder)
    {
        builder.ToTable("PlaySessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.TitleId).HasMaxLength(Game.TitleIdLength);
        builder.Property(s => s.TitleName).HasMaxLength(PlaySession.NameMaxLength).IsRequired();
        builder.Property(s => s.Source).HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.StartedAt).HasConversion(NullableUtcTicks);
        builder.Property(s => s.EndedAt).HasConversion(NullableUtcTicks);
        builder.Property(s => s.LastSeenAt).HasConversion(NullableUtcTicks);
        builder.Ignore(s => s.IsOpen);

        // History outlives library edits: removing a game or console keeps its entries, unlinked.
        builder.HasOne<Game>().WithMany().HasForeignKey(s => s.GameId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<GameConsole>().WithMany().HasForeignKey(s => s.ConsoleId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(s => s.TitleId);
        builder.HasIndex(s => new { s.ConsoleId, s.EndedAt });
    }
}
