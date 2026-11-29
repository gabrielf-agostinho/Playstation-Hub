using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlayStationHub.Domain.Preferences;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class UserPreferencesConfiguration : IEntityTypeConfiguration<UserPreferences>
{
    public void Configure(EntityTypeBuilder<UserPreferences> builder)
    {
        builder.ToTable("UserPreferences");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.HubName).HasMaxLength(UserPreferences.HubNameMaxLength).IsRequired();
        builder.Property(p => p.AccentColor).HasConversion<string>().HasMaxLength(16);
        builder.Property(p => p.UpdatedAt).IsRequired();
    }
}
