namespace Hollow.Server.Contracts;

public sealed record RegisterRequest(string? Username, string? DisplayName, string? Password, string? InviteCode);

public sealed record LoginRequest(string? Username, string? Password);

public sealed record RefreshRequest(string? RefreshToken);

/// <summary>
/// Response of register, login and refresh.
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    CurrentUserDto User);
