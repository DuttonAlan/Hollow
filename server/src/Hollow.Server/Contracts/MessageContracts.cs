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
    PinDto? Pin,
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
        m.PinnedAt == null ? null : new PinDto(m.PinnedById!.Value, m.PinnedAt.Value),
        m.CreatedAt,
        m.EditedAt,
        null);
}

/// <summary>
/// Where a page of messages starts: at most one of the message IDs is set, none for the newest messages.
/// </summary>
public sealed record MessageCursor(Guid? Before = null, Guid? After = null, Guid? Around = null);

/// <summary>
/// A page of messages, oldest first. <see cref="Authors"/> are the users who wrote them, wrote the messages they
/// answer or pinned them, including ones who are no longer members. <see cref="HasMore"/> says whether there are
/// older messages than the page, <see cref="HasNewer"/> whether there are newer ones.
/// </summary>
public sealed record MessagePage(
    IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Authors, bool HasMore, bool HasNewer);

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

/// <summary>
/// Who pinned a message to its conversation, and when.
/// </summary>
public sealed record PinDto(Guid UserId, DateTimeOffset PinnedAt);

/// <summary>
/// A conversation's pinned messages, most recently pinned first. <see cref="Users"/> are their authors, the authors
/// of the messages they answer and the members who pinned them.
/// </summary>
public sealed record PinnedMessages(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Users);

/// <summary>
/// Messages that match a search, newest first. <see cref="Users"/> are their authors and the authors of the
/// messages they answer. With <see cref="HasMore"/>, the next page comes from searching before the last of them.
/// </summary>
public sealed record SearchResults(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Users, bool HasMore);
