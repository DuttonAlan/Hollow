using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// Another user, as anyone can see them.
/// </summary>
public sealed record UserDto(Guid Id, string Username, string DisplayName)
{
    public static UserDto From(User user) => new(user.Id, user.Username, user.DisplayName);
}

/// <summary>
/// The signed-in user.
/// </summary>
public sealed record CurrentUserDto(Guid Id, string Username, string DisplayName, bool IsAdmin)
{
    public static CurrentUserDto From(User user) => new(user.Id, user.Username, user.DisplayName, user.IsAdmin);
}
