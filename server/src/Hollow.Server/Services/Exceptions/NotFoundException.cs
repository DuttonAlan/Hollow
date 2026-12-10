namespace Hollow.Server.Services.Exceptions;

/// <summary>
/// Something doesn't exist, or the caller may not know that it does. Answered with 404.
/// </summary>
public sealed class NotFoundException() : Exception("Not found.");
