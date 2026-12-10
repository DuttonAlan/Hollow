using System.Linq.Expressions;
using Hollow.Server.Data.Entities;
using Hollow.Server.Users;

namespace Hollow.Server.Conversations;

public sealed record MessageDto(
    Guid Id,
    Guid ConversationId,
    Guid AuthorId,
    string Content,
    DateTimeOffset CreatedAt,
    string? Nonce = null);

public sealed record ConversationDto(
    Guid Id,
    ConversationKind Kind,
    string? Name,
    IReadOnlyList<UserDto> Members,
    MessageDto? LastMessage,
    DateTimeOffset LastActivityAt)
{
    /// <summary>
    /// EF projection, translated to one SQL query.
    /// </summary>
    public static readonly Expression<Func<Conversation, ConversationDto>> Projection = c => new ConversationDto(
        c.Id,
        c.Kind,
        c.Name,
        c.Members
            .OrderBy(m => m.JoinedAt)
            .Select(m => new UserDto(m.User.Id, m.User.Username, m.User.DisplayName))
            .ToList(),
        c.Messages
            .OrderByDescending(m => m.Id)
            .Select(m => new MessageDto(m.Id, m.ConversationId, m.AuthorId, m.Content, m.CreatedAt, null))
            .FirstOrDefault(),
        c.LastActivityAt);
}

/// <summary>
/// A page of messages, oldest first.
/// </summary>
public sealed record MessagePage(IReadOnlyList<MessageDto> Messages, bool HasMore);
