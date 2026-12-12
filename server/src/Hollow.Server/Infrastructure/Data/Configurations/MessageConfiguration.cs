using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        // Cursor pagination: WHERE conversation_id = @c AND id < @cursor ORDER BY id DESC
        builder.HasIndex(m => new { m.ConversationId, m.Id });
        builder.HasOne(m => m.Conversation).WithMany(c => c.Messages).HasForeignKey(m => m.ConversationId);
        builder.HasOne(m => m.Author).WithMany().HasForeignKey(m => m.AuthorId).OnDelete(DeleteBehavior.Restrict);
        // Replies stay when the message they answer is deleted.
        builder.HasOne(m => m.ReplyTo).WithMany().HasForeignKey(m => m.ReplyToId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(m => m.PinnedBy).WithMany().HasForeignKey(m => m.PinnedById).OnDelete(DeleteBehavior.Restrict);

        // A conversation's pins, most recent first. Only the few pinned messages are in the index.
        builder.HasIndex(m => new { m.ConversationId, m.PinnedAt }).HasFilter("pinned_at IS NOT NULL");

        // Search: ILIKE '%word%' can use trigrams, so any part of a word matches.
        builder.HasIndex(m => m.Content).HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}
