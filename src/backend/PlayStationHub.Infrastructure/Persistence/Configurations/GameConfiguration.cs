using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlayStationHub.Domain.Games;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class GameConfiguration : IEntityTypeConfiguration<Game>
{
    /// <summary>The library is sorted by date; SQLite cannot order DateTimeOffset values, so they are stored as UTC ticks.</summary>
    private static readonly ValueConverter<DateTimeOffset, long> UtcTicks = new(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));

    private static readonly ValueConverter<DateTimeOffset?, long?> NullableUtcTicks = new(
        v => v.HasValue ? v.Value.UtcTicks : null,
        v => v.HasValue ? new DateTimeOffset(v.Value, TimeSpan.Zero) : null);

    public void Configure(EntityTypeBuilder<Game> builder)
    {
        builder.ToTable("Games");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Title).HasMaxLength(Game.TitleMaxLength).IsRequired();
        builder.Property(g => g.SearchName).HasMaxLength(Game.TitleMaxLength).IsRequired();
        builder.Property(g => g.TitleId).HasMaxLength(Game.TitleIdLength);
        builder.Property(g => g.Platform).HasConversion<string>().HasMaxLength(16);
        builder.Property(g => g.Category).HasMaxLength(Game.CategoryMaxLength);
        builder.Property(g => g.CoverImageId).HasMaxLength(64);
        builder.Property(g => g.Source).HasConversion<string>().HasMaxLength(16);
        builder.Property(g => g.CreatedAt).HasConversion(UtcTicks);
        builder.Property(g => g.UpdatedAt).HasConversion(UtcTicks);
        builder.Property(g => g.LastPlayedAt).HasConversion(NullableUtcTicks);
        builder.HasIndex(g => g.LastPlayedAt);

        builder.HasIndex(g => g.TitleId).IsUnique();
        builder.HasIndex(g => g.SearchName);
        builder.HasIndex(g => g.Category);
    }
}
