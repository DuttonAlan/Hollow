namespace Hollow.Server.Services.Exceptions;

/// <summary>
/// An upload is over the size limit. Answered with 413 and the message.
/// </summary>
public sealed class FileTooLargeException() : Exception("This file is too large.");
