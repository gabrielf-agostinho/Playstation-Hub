using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlayStationHub.Domain.Psn;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class PsnAccountConfiguration : IEntityTypeConfiguration<PsnAccount>
{
    public void Configure(EntityTypeBuilder<PsnAccount> builder)
    {
        builder.ToTable("PsnAccount");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.OnlineId).HasMaxLength(PsnAccount.OnlineIdMaxLength).IsRequired();
        builder.Property(a => a.AvatarImageId).HasMaxLength(64);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(a => a.LastError).HasMaxLength(PsnAccount.ErrorMaxLength);
        builder.OwnsOne(a => a.EarnedTrophies, counts =>
        {
            counts.Property(c => c.Bronze).HasColumnName("EarnedBronze");
            counts.Property(c => c.Silver).HasColumnName("EarnedSilver");
            counts.Property(c => c.Gold).HasColumnName("EarnedGold");
            counts.Property(c => c.Platinum).HasColumnName("EarnedPlatinum");
            counts.Ignore(c => c.Total);
        });
    }
}
