using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

public sealed record SendMessageRequest(
    string? Content, string? Nonce, IReadOnlyList<Guid>? AttachmentIds = null, Guid? ReplyToId = null);

public sealed record EditMessageRequest(string? Content);

public sealed record MessageDto(
    Guid Id,
    Guid ConversationId,
    Guid AuthorId,
    string Content,
    IReadOnlyList<AttachmentDto> Attachments,
    ReplyDto? ReplyTo,
    IReadOnlyList<ReactionDto> Reactions,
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
        m.CreatedAt,
        m.EditedAt,
        null);
}

/// <summary>
/// A page of messages, oldest first. <see cref="Authors"/> are the users who wrote them, including ones who
/// are no longer members.
/// </summary>
public sealed record MessagePage(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Authors, bool HasMore);

/// <summary>
/// The message a reply answers, as far as the reply shows it: the start of its text and how many files it has.
/// </summary>
public sealed record ReplyDto(Guid Id, Guid AuthorId, string Content, int AttachmentCount)
{
    /// <summary>
    /// Longer text is cut off, as a quote shows only its start.
    /// </summary>
    public const int MaxContentLength = 200;
}

/// <summary>
/// One user's emoji on a message. A message's reactions are in the order they were added.
/// </summary>
public sealed record ReactionDto(Guid UserId, string Emoji);
