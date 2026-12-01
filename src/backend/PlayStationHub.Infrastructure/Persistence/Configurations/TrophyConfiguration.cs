using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PlayStationHub.Domain.Trophies;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class TrophyTitleConfiguration : IEntityTypeConfiguration<TrophyTitle>
{
    public void Configure(EntityTypeBuilder<TrophyTitle> builder)
    {
        builder.ToTable("TrophyTitles");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.NpCommunicationId).HasMaxLength(32).IsRequired();
        builder.Property(t => t.NpServiceName).HasMaxLength(16).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(TrophyTitle.NameMaxLength).IsRequired();
        builder.Property(t => t.Platform).HasMaxLength(32);
        builder.Property(t => t.IconImageId).HasMaxLength(64);
        builder.Property(t => t.LastUpdatedAt).HasConversion(TrophyTicks.Required);
        builder.Property(t => t.TrophiesSyncedAt).HasConversion(TrophyTicks.Optional);
        builder.OwnsOne(t => t.DefinedTrophies, Counts("Defined"));
        builder.OwnsOne(t => t.EarnedTrophies, Counts("Earned"));
        builder.HasMany(t => t.Trophies).WithOne().HasForeignKey(t => t.TrophyTitleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Trophies).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(t => t.NpCommunicationId).IsUnique();
        builder.HasIndex(t => t.LastUpdatedAt);
    }

    private static Action<OwnedNavigationBuilder<TrophyTitle, PlayStationHub.Domain.Psn.TrophyCounts>> Counts(string prefix) => counts =>
    {
        counts.Property(c => c.Bronze).HasColumnName($"{prefix}Bronze");
        counts.Property(c => c.Silver).HasColumnName($"{prefix}Silver");
        counts.Property(c => c.Gold).HasColumnName($"{prefix}Gold");
        counts.Property(c => c.Platinum).HasColumnName($"{prefix}Platinum");
        counts.Ignore(c => c.Total);
    };
}

internal sealed class TrophyConfiguration : IEntityTypeConfiguration<Trophy>
{
    public void Configure(EntityTypeBuilder<Trophy> builder)
    {
        builder.ToTable("Trophies");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.GroupId).HasMaxLength(16);
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(16);
        builder.Property(t => t.Name).HasMaxLength(Trophy.TextMaxLength).IsRequired();
        builder.Property(t => t.Detail).HasMaxLength(Trophy.TextMaxLength);
        builder.Property(t => t.IconUrl).HasMaxLength(512);
        builder.Property(t => t.EarnedAt).HasConversion(TrophyTicks.Optional);
        builder.HasIndex(t => new { t.TrophyTitleId, t.TrophyId }).IsUnique();
        builder.HasIndex(t => t.EarnedAt);
    }
}

/// <summary>Trophy dates are sorted and filtered; SQLite needs them as UTC ticks.</summary>
internal static class TrophyTicks
{
    public static readonly ValueConverter<DateTimeOffset, long> Required = new(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));

    public static readonly ValueConverter<DateTimeOffset?, long?> Optional = new(
        v => v.HasValue ? v.Value.UtcTicks : null,
        v => v.HasValue ? new DateTimeOffset(v.Value, TimeSpan.Zero) : null);
}
