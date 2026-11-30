using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlayStationHub.Domain.Monitoring;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class MonitoringSettingsConfiguration : IEntityTypeConfiguration<MonitoringSettings>
{
    public void Configure(EntityTypeBuilder<MonitoringSettings> builder)
    {
        builder.ToTable("MonitoringSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.UpdatedAt).IsRequired();
        builder.Ignore(s => s.Interval);
        builder.Ignore(s => s.FreshnessWindow);
    }
}
