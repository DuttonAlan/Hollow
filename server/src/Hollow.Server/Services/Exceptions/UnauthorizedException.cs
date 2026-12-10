namespace Hollow.Server.Services.Exceptions;

/// <summary>
/// The caller's credentials or refresh token don't work. Answered with 401 and the message.
/// </summary>
public sealed class UnauthorizedException(string message) : Exception(message);
