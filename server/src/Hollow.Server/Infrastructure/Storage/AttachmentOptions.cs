namespace Hollow.Server.Infrastructure.Storage;

public sealed class AttachmentOptions
{
    public const string Section = "Attachments";

    /// <summary>
    /// Folder the files are stored in. Relative paths start at the server's content root.
    /// </summary>
    public string Path { get; set; } = "storage";

    /// <summary>
    /// Largest accepted file.
    /// </summary>
    public long MaxFileBytes { get; set; } = 25 * 1024 * 1024;

    /// <summary>
    /// Uploads that no message uses are deleted after this time.
    /// </summary>
    public int UnsentLifetimeHours { get; set; } = 24;
}
