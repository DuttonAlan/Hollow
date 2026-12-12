using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.Storage;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// The server's soundboard: short sounds anyone in a call can play to everyone in it. Anyone can add one and anyone
/// can delete one; everyone hears about both. Clients convert what the user picks to WAV, so the server can tell
/// the length exactly without decoding other formats.
/// </summary>
public sealed partial class SoundService(
    HollowDbContext db, ConnectionRegistry gateway, IFileStore files, ILogger<SoundService> logger)
{
    public const int MaxNameLength = 32;

    public const int MaxSounds = 50;

    public const int MaxDurationMs = 5_000;

    /// <summary>
    /// Room for <see cref="MaxDurationMs"/> of stereo at the highest sample rate.
    /// </summary>
    public const long MaxFileBytes = 1024 * 1024;

    public async Task<SoundDto> CreateAsync(Guid userId, string? name, string? emoji, Stream upload, CancellationToken ct)
    {
        name = (name ?? "").Trim();
        if (name.Length is 0 or > MaxNameLength || name.Any(char.IsControl))
        {
            throw new ValidationException("name", $"Give the sound a name of up to {MaxNameLength} characters.");
        }

        emoji = string.IsNullOrWhiteSpace(emoji) ? null : emoji.Trim();
        if (emoji is not null && ReactionService.EmojiError(emoji) is { } emojiError)
        {
            throw new ValidationException("emoji", emojiError);
        }

        if (upload.Length > MaxFileBytes)
        {
            throw new FileTooLargeException();
        }

        if (await db.Sounds.CountAsync(ct) >= MaxSounds)
        {
            throw new ValidationException("name", $"The soundboard can have at most {MaxSounds} sounds.");
        }

        var bytes = new byte[upload.Length];
        await upload.ReadExactlyAsync(bytes, ct);
        var audio = WaveAudio.Read(bytes) ?? throw new ValidationException("file", "Use a WAV file of 16-bit PCM.");
        if (audio.DurationMs > MaxDurationMs)
        {
            throw new ValidationException("file", $"Sounds can be at most {MaxDurationMs / 1000} seconds long.");
        }

        var sound = new Sound { Name = name, Emoji = emoji, DurationMs = audio.DurationMs, CreatedById = userId };
        using (var content = new MemoryStream(audio.Content))
        {
            await files.SaveAsync(KeyOf(sound.Id), content, ct);
        }

        db.Sounds.Add(sound);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await DeleteFileAsync(sound.Id);
            throw;
        }

        var dto = SoundDto.From(sound);
        await gateway.SendToEveryoneAsync(GatewayEnvelope.Create(GatewayEvents.SoundCreated, dto), CancellationToken.None);
        return dto;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        if (await db.Sounds.Where(s => s.Id == id).ExecuteDeleteAsync(ct) == 0)
        {
            throw new NotFoundException();
        }

        await DeleteFileAsync(id);
        await gateway.SendToEveryoneAsync(
            GatewayEnvelope.Create(GatewayEvents.SoundDeleted, new DeletedData(id)), CancellationToken.None);
    }

    public async Task<Stream> OpenAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Sounds.AnyAsync(s => s.Id == id, ct))
        {
            throw new NotFoundException();
        }

        return await files.OpenReadAsync(KeyOf(id), ct) ?? throw new NotFoundException();
    }

    private static string KeyOf(Guid id) => $"sounds/{id:N}.wav";

    /// <summary>
    /// Not cancellable, as it finishes or undoes a change. A failure is only logged, as the file is no longer used.
    /// </summary>
    private async Task DeleteFileAsync(Guid id)
    {
        try
        {
            await files.DeleteAsync(KeyOf(id), CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogDeleteFailed(logger, ex, id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete the audio of sound {SoundId}")]
    private static partial void LogDeleteFailed(ILogger logger, Exception ex, Guid soundId);
}
