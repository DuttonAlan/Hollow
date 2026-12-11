using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasIndex(u => u.Username).IsUnique();
        builder.Property(u => u.Username).HasMaxLength(32);
        builder.Property(u => u.DisplayName).HasMaxLength(64);
        builder.Property(u => u.StatusEmoji).HasMaxLength(32);
        builder.Property(u => u.StatusText).HasMaxLength(128);
        builder.HasIndex(u => u.StatusExpiresAt).HasFilter("status_expires_at IS NOT NULL");
    }
}
