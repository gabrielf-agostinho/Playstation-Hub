using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PlayStationHub.Domain.Security;

namespace PlayStationHub.Infrastructure.Persistence.Configurations;

internal sealed class AdministratorCredentialConfiguration : IEntityTypeConfiguration<AdministratorCredential>
{
    public void Configure(EntityTypeBuilder<AdministratorCredential> builder)
    {
        builder.ToTable("AdministratorCredentials");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(c => c.SecurityStamp).HasMaxLength(64).IsRequired();
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();
    }
}
