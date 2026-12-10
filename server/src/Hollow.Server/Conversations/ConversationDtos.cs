using System.Linq.Expressions;
using Hollow.Server.Attachments;
using Hollow.Server.Data.Entities;
using Hollow.Server.Users;

namespace Hollow.Server.Conversations;

public sealed record MessageDto(
    Guid Id,
    Guid ConversationId,
    Guid AuthorId,
    string Content,
    IReadOnlyList<AttachmentDto> Attachments,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt = null,
    string? Nonce = null)
{
    /// <summary>
    /// EF projection, translated to SQL. <see cref="ConversationDto.Projection"/> repeats it, as EF can't nest one
    /// projection in another.
    /// </summary>
    public static readonly Expression<Func<Message, MessageDto>> Projection = m => new MessageDto(
        m.Id,
        m.ConversationId,
        m.AuthorId,
        m.Content,
        m.Attachments
            .OrderBy(a => a.Position)
            .Select(a => new AttachmentDto(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Width, a.Height))
            .ToList(),
        m.CreatedAt,
        m.EditedAt,
        null);
}

/// <summary>
/// A conversation as one of its members sees it: <see cref="UnreadCount"/> differs per member.
/// </summary>
public sealed record ConversationDto(
    Guid Id,
    ConversationKind Kind,
    string? Name,
    Guid? OwnerId,
    IReadOnlyList<UserDto> Members,
    MessageDto? LastMessage,
    DateTimeOffset LastActivityAt,
    int UnreadCount)
{
    /// <summary>
    /// EF projection from a membership, translated to one SQL query.
    /// </summary>
    public static readonly Expression<Func<ConversationMember, ConversationDto>> Projection = me => new ConversationDto(
        me.Conversation.Id,
        me.Conversation.Kind,
        me.Conversation.Name,
        me.Conversation.OwnerId,
        me.Conversation.Members
            .OrderBy(m => m.JoinedAt)
            .ThenBy(m => m.UserId)
            .Select(m => new UserDto(m.User.Id, m.User.Username, m.User.DisplayName))
            .ToList(),
        me.Conversation.Messages
            .OrderByDescending(m => m.Id)
            .Select(m => new MessageDto(
                m.Id,
                m.ConversationId,
                m.AuthorId,
                m.Content,
                m.Attachments
                    .OrderBy(a => a.Position)
                    .Select(a => new AttachmentDto(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Width, a.Height))
                    .ToList(),
                m.CreatedAt,
                m.EditedAt,
                null))
            .FirstOrDefault(),
        me.Conversation.LastActivityAt,
        // Comparing with the empty ID instead of checking for null keeps this a range scan on (conversation_id, id).
        me.Conversation.Messages.Count(m =>
            m.Id.CompareTo(me.LastReadMessageId ?? Guid.Empty) > 0 && m.AuthorId != me.UserId));
}

/// <summary>
/// A page of messages, oldest first. <see cref="Authors"/> are the users who wrote them, including ones who
/// are no longer members.
/// </summary>
public sealed record MessagePage(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Authors, bool HasMore);
