namespace Hollow.Server.Services.Exceptions;

/// <summary>
/// The request has invalid fields. Answered with 400 and the messages per request field.
/// </summary>
public sealed class ValidationException(Dictionary<string, string[]> errors) : Exception("The request is invalid.")
{
    public ValidationException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] })
    {
    }

    public Dictionary<string, string[]> Errors { get; } = errors;
}
