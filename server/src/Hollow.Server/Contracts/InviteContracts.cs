namespace Hollow.Server.Contracts;

public sealed record CreateInviteRequest(int? ExpiresInHours);

public sealed record InviteDto(Guid Id, string Code, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt);
