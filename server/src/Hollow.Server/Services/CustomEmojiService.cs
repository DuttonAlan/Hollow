using System.Text.RegularExpressions;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services;

/// <summary>
/// The server's own emoji, written as <c>:name:</c> in messages and reactions. Anyone can add one and anyone can
/// delete one; everyone hears about both. Messages and reactions keep the text, so a deleted emoji's name shows as
/// it is written.
/// </summary>
public sealed partial class CustomEmojiService(
    HollowDbContext db,
    ConnectionRegistry gateway,
    IFileStore files,
    ImageProcessor images,
    IOptions<AttachmentOptions> options,
    ILogger<CustomEmojiService> logger)
{
    public const int MinNameLength = 2;

    /// <summary>
    /// With the colons around it, the name fits <see cref="ReactionService.MaxEmojiLength"/>.
    /// </summary>
    public const int MaxNameLength = 30;

    public const int MaxEmoji = 250;

    /// <summary>
    /// The name in <c>:name:</c>, if the text is exactly that, or null.
    /// </summary>
    public static string? NameIn(string text) => Written().Match(text) is { Success: true } match ? match.Groups[1].Value : null;

    public async Task<CustomEmojiDto> CreateAsync(Guid userId, string? name, Stream upload, CancellationToken ct)
    {
        name = (name ?? "").Trim().Trim(':').ToLowerInvariant();
        if (!Name().IsMatch(name))
        {
            throw new ValidationException(
                "name", $"Use {MinNameLength} to {MaxNameLength} lower-case letters, digits or underscores.");
        }

        if (upload.Length > options.Value.MaxFileBytes)
        {
            throw new FileTooLargeException();
        }

        if (await db.CustomEmoji.CountAsync(ct) >= MaxEmoji)
        {
            throw new ValidationException("name", $"The server can have at most {MaxEmoji} emoji.");
        }

        if (await db.CustomEmoji.AnyAsync(e => e.Name == name, ct))
        {
            throw NameTaken(name);
        }

        EmojiImage image;
        try
        {
            image = await images.CreateEmojiAsync(upload, ct);
        }
        catch (AnimationTooLargeException)
        {
            throw new ValidationException("file",
                $"Animated GIFs can be at most {EmojiImage.MaxAnimatedBytes / 1024} KB and {EmojiImage.MaxAnimatedEdge}×{EmojiImage.MaxAnimatedEdge} pixels.");
        }
        catch (InvalidDataException)
        {
            throw new ValidationException("file", "Use a JPEG, PNG, GIF or WebP image.");
        }

        var emoji = new CustomEmoji { Name = name, IsAnimated = image.IsAnimated, CreatedById = userId };
        var key = KeyOf(emoji.Id, emoji.IsAnimated);
        using (var content = new MemoryStream(image.Content))
        {
            await files.SaveAsync(key, content, ct);
        }

        db.CustomEmoji.Add(emoji);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Someone took the name at the same moment.
            await DeleteFileAsync(key, emoji.Id);
            throw NameTaken(name);
        }
        catch
        {
            await DeleteFileAsync(key, emoji.Id);
            throw;
        }

        var dto = CustomEmojiDto.From(emoji);
        await gateway.SendToEveryoneAsync(GatewayEnvelope.Create(GatewayEvents.EmojiCreated, dto), CancellationToken.None);
        return dto;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var animated = await db.CustomEmoji
            .Where(e => e.Id == id)
            .Select(e => (bool?)e.IsAnimated)
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
        if (await db.CustomEmoji.Where(e => e.Id == id).ExecuteDeleteAsync(ct) == 0)
        {
            // Deleted by someone else at the same moment, who sends the event.
            throw new NotFoundException();
        }

        await DeleteFileAsync(KeyOf(id, animated), id);
        await gateway.SendToEveryoneAsync(
            GatewayEnvelope.Create(GatewayEvents.EmojiDeleted, new DeletedData(id)), CancellationToken.None);
    }

    /// <summary>
    /// The picture and its media type.
    /// </summary>
    public async Task<(Stream Content, string ContentType)> OpenAsync(Guid id, CancellationToken ct)
    {
        var animated = await db.CustomEmoji
            .Where(e => e.Id == id)
            .Select(e => (bool?)e.IsAnimated)
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
        var content = await files.OpenReadAsync(KeyOf(id, animated), ct) ?? throw new NotFoundException();
        return (content, animated ? "image/gif" : "image/webp");
    }

    private static string KeyOf(Guid id, bool animated) => $"emoji/{id:N}.{(animated ? "gif" : "webp")}";

    private static ValidationException NameTaken(string name) =>
        new("name", $"There is already an emoji called :{name}:.");

    /// <summary>
    /// Not cancellable, as it finishes or undoes a change. A failure is only logged, as the file is no longer used.
    /// </summary>
    private async Task DeleteFileAsync(string key, Guid id)
    {
        try
        {
            await files.DeleteAsync(key, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogDeleteFailed(logger, ex, id);
        }
    }

    [GeneratedRegex("^[a-z0-9_]{2,30}$")]
    private static partial Regex Name();

    [GeneratedRegex("^:([a-z0-9_]{2,30}):$")]
    private static partial Regex Written();

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete the picture of emoji {EmojiId}")]
    private static partial void LogDeleteFailed(ILogger logger, Exception ex, Guid emojiId);
}
