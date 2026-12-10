namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// Keeps the bytes of uploaded files. Keys are made by the server and consist of letters, digits, '.' and '/'.
/// </summary>
public interface IFileStore
{
    /// <summary>
    /// Stores the content under the key. A failed or cancelled save leaves nothing readable behind.
    /// </summary>
    Task SaveAsync(string key, Stream content, CancellationToken ct);

    /// <summary>
    /// Opens the file as a seekable stream, or returns null if there is none under the key.
    /// </summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);

    /// <summary>
    /// Deletes the file. Does nothing if there is none under the key.
    /// </summary>
    Task DeleteAsync(string key, CancellationToken ct);
}
