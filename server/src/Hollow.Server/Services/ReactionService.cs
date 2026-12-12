using System.Globalization;
using System.Text;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Emoji reactions on messages, Unicode emoji or the server's own as <c>:name:</c>. Any member of a conversation can
/// react to its messages and remove their own reactions. Adding one that is there already or removing one that isn't changes nothing and sends no event.
/// </summary>
public sealed class ReactionService(HollowDbContext db, ConnectionRegistry gateway)
{
    /// <summary>
    /// Room for the longest emoji sequences, such as flags and families.
    /// </summary>
    public const int MaxEmojiLength = 32;

    /// <summary>
    /// Different emoji on one message, from everyone together.
    /// </summary>
    public const int MaxEmojiPerMessage = 20;

    public async Task AddAsync(Guid messageId, Guid userId, string emoji, CancellationToken ct)
    {
        if (CustomEmojiService.NameIn(emoji) is { } name)
        {
            if (!await db.CustomEmoji.AnyAsync(e => e.Name == name, ct))
            {
                throw new ValidationException("emoji", $"There is no emoji called :{name}:.");
            }
        }
        else if (EmojiError(emoji) is { } error)
        {
            throw new ValidationException("emoji", error);
        }

        var conversationId = await FindConversationAsync(messageId, userId, ct);
        if (await db.Reactions.AnyAsync(r => r.MessageId == messageId && r.UserId == userId && r.Emoji == emoji, ct))
        {
            return;
        }

        var emojiOnMessage = await db.Reactions
            .Where(r => r.MessageId == messageId)
            .Select(r => r.Emoji)
            .Distinct()
            .ToListAsync(ct);
        if (!emojiOnMessage.Contains(emoji) && emojiOnMessage.Count >= MaxEmojiPerMessage)
        {
            throw new ValidationException("emoji", $"A message can have at most {MaxEmojiPerMessage} different emoji.");
        }

        db.Reactions.Add(new Reaction { MessageId = messageId, UserId = userId, Emoji = emoji });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Added on another device at the same moment, which sends the event.
            return;
        }
        catch (DbUpdateException ex) when (ex.IsForeignKeyViolation())
        {
            // The message was deleted in the meantime.
            throw new NotFoundException();
        }

        await SendAsync(GatewayEvents.ReactionAdded, new ReactionData(conversationId, messageId, userId, emoji));
    }

    public async Task RemoveAsync(Guid messageId, Guid userId, string emoji, CancellationToken ct)
    {
        var conversationId = await FindConversationAsync(messageId, userId, ct);
        var removed = await db.Reactions
            .Where(r => r.MessageId == messageId && r.UserId == userId && r.Emoji == emoji)
            .ExecuteDeleteAsync(ct);
        if (removed > 0)
        {
            await SendAsync(GatewayEvents.ReactionRemoved, new ReactionData(conversationId, messageId, userId, emoji));
        }
    }

    /// <summary>
    /// One emoji: a single character as people see it, made of symbols rather than letters or digits alone.
    /// </summary>
    public static string? EmojiError(string emoji)
    {
        const string error = "Use one emoji.";
        if (emoji.Length is 0 or > MaxEmojiLength || new StringInfo(emoji).LengthInTextElements != 1)
        {
            return error;
        }

        // Keycaps such as 1️⃣ start with a digit and end with an enclosing mark.
        var hasSymbol = emoji.EnumerateRunes().Any(r =>
            Rune.GetUnicodeCategory(r) is UnicodeCategory.OtherSymbol or UnicodeCategory.EnclosingMark);
        return hasSymbol ? null : error;
    }

    /// <summary>
    /// The conversation of the message, if the user is a member of it.
    /// </summary>
    private async Task<Guid> FindConversationAsync(Guid messageId, Guid userId, CancellationToken ct)
    {
        var conversationId = await db.Messages
            .Where(m => m.Id == messageId && m.Conversation.Members.Any(member => member.UserId == userId))
            .Select(m => (Guid?)m.ConversationId)
            .FirstOrDefaultAsync(ct);
        return conversationId ?? throw new NotFoundException();
    }

    /// <summary>
    /// Not cancellable: the change is saved, so members must hear about it.
    /// </summary>
    private async Task SendAsync(string eventType, ReactionData data)
    {
        var memberIds = await db.MemberIdsAsync(data.ConversationId, CancellationToken.None);
        await gateway.SendToUsersAsync(memberIds, GatewayEnvelope.Create(eventType, data), CancellationToken.None);
    }
}
