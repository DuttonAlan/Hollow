using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// A file. <see cref="Width"/> and <see cref="Height"/> are only set for images that have a thumbnail.
/// </summary>
public sealed record AttachmentDto(Guid Id, string FileName, string ContentType, long SizeBytes, int? Width, int? Height)
{
    public static AttachmentDto From(Attachment a) => new(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Width, a.Height);
}

/// <summary>
/// Where to download a file without an access token until <see cref="ExpiresAt"/>. <see cref="Url"/> is relative
/// to the server's address.
/// </summary>
public sealed record DownloadLinkDto(string Url, DateTimeOffset ExpiresAt);
