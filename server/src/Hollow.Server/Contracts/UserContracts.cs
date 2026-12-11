using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

public sealed record UpdateProfileRequest(string? DisplayName);

/// <summary>
/// <see cref="Color"/> is from 1 to <see cref="Services.AccountRules.AvatarColors"/>.
/// </summary>
public sealed record SetAvatarColorRequest(int? Color);

/// <summary>
/// <see cref="Emoji"/> and <see cref="Text"/> make the custom status; leaving both out clears it.
/// <see cref="ExpiresAt"/> clears it at that time.
/// </summary>
public sealed record SetStatusRequest(Availability? Availability, string? Emoji, string? Text, DateTimeOffset? ExpiresAt);

/// <summary>
/// The status a user wrote, such as "🎮 Playing until 10". Has an emoji, a text or both.
/// </summary>
public sealed record CustomStatusDto(string? Emoji, string? Text, DateTimeOffset? ExpiresAt);

/// <summary>
/// Another user, as anyone can see them. <see cref="CustomStatus"/> is null when there is none or it expired.
/// </summary>
public sealed record UserDto(
    Guid Id,
    string Username,
    string DisplayName,
    Guid? AvatarId,
    int AvatarColor,
    Availability Availability,
    CustomStatusDto? CustomStatus)
{
    /// <summary>
    /// EF projection, translated to SQL.
    /// </summary>
    public static readonly Expression<Func<User, UserDto>> Projection = u => new UserDto(
        u.Id,
        u.Username,
        u.DisplayName,
        u.AvatarId,
        u.AvatarColor,
        u.Availability,
        (u.StatusEmoji == null && u.StatusText == null) || u.StatusExpiresAt <= DateTimeOffset.UtcNow
            ? null
            : new CustomStatusDto(u.StatusEmoji, u.StatusText, u.StatusExpiresAt));

    public static UserDto From(User user) =>
        new(user.Id, user.Username, user.DisplayName, user.AvatarId, user.AvatarColor, user.Availability, CustomStatusOf(user));

    public static CustomStatusDto? CustomStatusOf(User user) =>
        (user.StatusEmoji is null && user.StatusText is null) || user.StatusExpiresAt <= DateTimeOffset.UtcNow
            ? null
            : new CustomStatusDto(user.StatusEmoji, user.StatusText, user.StatusExpiresAt);
}

/// <summary>
/// The signed-in user.
/// </summary>
public sealed record CurrentUserDto(
    Guid Id,
    string Username,
    string DisplayName,
    Guid? AvatarId,
    int AvatarColor,
    Availability Availability,
    CustomStatusDto? CustomStatus,
    bool IsAdmin)
{
    public static CurrentUserDto From(User user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        user.AvatarId,
        user.AvatarColor,
        user.Availability,
        UserDto.CustomStatusOf(user),
        user.IsAdmin);
}
