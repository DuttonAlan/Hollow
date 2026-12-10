namespace Hollow.Server.Services.Exceptions;

/// <summary>
/// The caller may see something but not do this with it. Answered with 403 and the message.
/// </summary>
public sealed class ForbiddenException(string message) : Exception(message);
