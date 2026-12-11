using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services;

/// <summary>
/// The files of profile and group pictures. Each picture has its own ID and never changes, so replacing one
/// stores a new file and deletes the old one. Any signed-in user may open a picture whose ID they know.
/// </summary>
public sealed partial class AvatarService(
    IFileStore files, ImageProcessor images, IOptions<AttachmentOptions> options, ILogger<AvatarService> logger)
{
    /// <summary>
    /// Makes a picture from the upload and stores it. Returns its ID.
    /// </summary>
    public async Task<Guid> StoreAsync(Stream upload, AvatarCrop crop, CancellationToken ct)
    {
        if (upload.Length > options.Value.MaxFileBytes)
        {
            throw new FileTooLargeException();
        }

        var square = SquareOf(crop);
        byte[] webp;
        try
        {
            webp = await images.CreateAvatarAsync(upload, square, ct);
        }
        catch (InvalidDataException)
        {
            throw new ValidationException("file", "Use a JPEG, PNG, GIF or WebP image.");
        }

        var id = Ids.New();
        using var content = new MemoryStream(webp);
        await files.SaveAsync(KeyOf(id), content, ct);
        return id;
    }

    public async Task<Stream> OpenAsync(Guid id, CancellationToken ct) =>
        await files.OpenReadAsync(KeyOf(id), ct) ?? throw new NotFoundException();

    /// <summary>
    /// Deletes the picture's file, if there is one. A failure is only logged, as the picture is no longer used.
    /// Not cancellable, as it finishes a change that was already saved.
    /// </summary>
    public async Task DeleteAsync(Guid? id)
    {
        if (id is not { } avatarId)
        {
            return;
        }

        try
        {
            await files.DeleteAsync(KeyOf(avatarId), CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogDeleteFailed(logger, ex, avatarId);
        }
    }

    private static string KeyOf(Guid id) => $"avatars/{id:N}.webp";

    private static CropSquare? SquareOf(AvatarCrop crop)
    {
        if (crop is { CropX: null, CropY: null, CropSize: null })
        {
            return null;
        }

        if (crop is not { CropX: >= 0 and var x, CropY: >= 0 and var y, CropSize: > 0 and var size })
        {
            throw new ValidationException("crop", "Give cropX, cropY and cropSize together, none below 0 and the size above 0.");
        }

        return new CropSquare(x, y, size);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete picture {AvatarId}")]
    private static partial void LogDeleteFailed(ILogger logger, Exception ex, Guid avatarId);
}
