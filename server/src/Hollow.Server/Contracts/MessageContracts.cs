using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

public sealed record SendMessageRequest(string? Content, string? Nonce, IReadOnlyList<Guid>? AttachmentIds = null);

public sealed record EditMessageRequest(string? Content);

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
/// A page of messages, oldest first. <see cref="Authors"/> are the users who wrote them, including ones who
/// are no longer members.
/// </summary>
public sealed record MessagePage(IReadOnlyList<MessageDto> Messages, IReadOnlyList<UserDto> Authors, bool HasMore);
