using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Infrastructure.Data;

public class HollowDbContext(DbContextOptions<HollowDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Invite> Invites => Set<Invite>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMember> ConversationMembers => Set<ConversationMember>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Reaction> Reactions => Set<Reaction>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PinnedUser> PinnedUsers => Set<PinnedUser>();
    public DbSet<CustomEmoji> CustomEmoji => Set<CustomEmoji>();
    public DbSet<Sound> Sounds => Set<Sound>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Trigram indexes for message search, see MessageConfiguration.
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HollowDbContext).Assembly);
    }
}
