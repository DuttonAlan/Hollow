using Hollow.Server.Users;

namespace Hollow.Server.Auth;

/// <summary>
/// Response of register, login and refresh.
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    CurrentUserDto User);
