using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class PinnedUserConfiguration : IEntityTypeConfiguration<PinnedUser>
{
    public void Configure(EntityTypeBuilder<PinnedUser> builder)
    {
        builder.HasKey(p => new { p.UserId, p.PinnedUserId });
        builder.HasIndex(p => p.PinnedUserId);
        builder.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.Pinned).WithMany().HasForeignKey(p => p.PinnedUserId).OnDelete(DeleteBehavior.Cascade);
    }
}
