using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

public sealed record CreateDirectRequest(Guid UserId);

public sealed record MarkReadRequest(Guid MessageId);

public sealed record MuteRequest(bool Muted);

public sealed record HideRequest(bool Hidden);

public sealed record CreateGroupRequest(string? Name, IReadOnlyList<Guid>? MemberIds);

public sealed record RenameGroupRequest(string? Name);

public sealed record AddMembersRequest(IReadOnlyList<Guid>? MemberIds);

/// <summary>
/// A conversation as one of its members sees it: <see cref="UnreadCount"/>, <see cref="IsMuted"/> and
/// <see cref="IsHidden"/> differ per member.
/// </summary>
public sealed record ConversationDto(
    Guid Id,
    ConversationKind Kind,
    string? Name,
    Guid? OwnerId,
    Guid? AvatarId,
    IReadOnlyList<UserDto> Members,
    MessageDto? LastMessage,
    DateTimeOffset LastActivityAt,
    int UnreadCount,
    bool IsMuted,
    bool IsHidden)
{
    /// <summary>
    /// EF projection from a membership, translated to one SQL query.
    /// </summary>
    public static readonly Expression<Func<ConversationMember, ConversationDto>> Projection = me => new ConversationDto(
        me.Conversation.Id,
        me.Conversation.Kind,
        me.Conversation.Name,
        me.Conversation.OwnerId,
        me.Conversation.AvatarId,
        me.Conversation.Members
            .OrderBy(m => m.JoinedAt)
            .ThenBy(m => m.UserId)
            .Select(m => m.User)
            .AsQueryable()
            .Select(UserDto.Projection)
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
                m.ReplyTo == null
                    ? null
                    : new ReplyDto(
                        m.ReplyTo.Id,
                        m.ReplyTo.AuthorId,
                        m.ReplyTo.Content.Substring(0, ReplyDto.MaxContentLength),
                        m.ReplyTo.Attachments.Count),
                m.Reactions
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => new ReactionDto(r.UserId, r.Emoji))
                    .ToList(),
                m.PinnedAt == null ? null : new PinDto(m.PinnedById!.Value, m.PinnedAt.Value),
                m.CreatedAt,
                m.EditedAt,
                null))
            .FirstOrDefault(),
        me.Conversation.LastActivityAt,
        // Comparing with the empty ID instead of checking for null keeps this a range scan on (conversation_id, id).
        me.Conversation.Messages.Count(m =>
            m.Id.CompareTo(me.LastReadMessageId ?? Guid.Empty) > 0 && m.AuthorId != me.UserId),
        me.IsMuted,
        me.IsHidden);
}
