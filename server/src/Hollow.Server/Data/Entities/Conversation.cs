namespace Hollow.Server.Data.Entities;

public enum ConversationKind
{
    Direct = 0,
    Group = 1,
}

public class Conversation
{
    public Guid Id { get; init; } = Ids.New();

    public ConversationKind Kind { get; init; }

    /// <summary>Only set for groups; direct conversations are named after the other member.</summary>
    public string? Name { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public ICollection<ConversationMember> Members { get; } = [];

    public ICollection<Message> Messages { get; } = [];
}
