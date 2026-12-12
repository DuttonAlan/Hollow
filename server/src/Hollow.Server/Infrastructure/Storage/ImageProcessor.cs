namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// Prepares uploaded images: removes their metadata and makes a thumbnail, or makes a picture for a profile or
/// group or a custom emoji. Only a few at a time, as decoding takes a lot of memory.
/// </summary>
public sealed class ImageProcessor : IDisposable
{
    private readonly SemaphoreSlim _slots = new(2);

    /// <summary>
    /// Writes the image without metadata to <paramref name="output"/>, leaving it at its start, and closes the input.
    /// Returns null if no thumbnail can be made. Throws <see cref="InvalidDataException"/> if the file is damaged.
    /// </summary>
    public async Task<Thumbnail?> ProcessAsync(Stream input, Stream output, ImageFormat format, CancellationToken ct)
    {
        await _slots.WaitAsync(ct);
        try
        {
            return await Task.Run(
                () =>
                {
                    using (var buffered = new BufferedStream(input, 64 * 1024))
                    {
                        ImageMetadata.Strip(buffered, output, format);
                    }

                    output.Position = 0;
                    var thumbnail = Thumbnail.Create(output);
                    output.Position = 0;
                    return thumbnail;
                },
                ct);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>
    /// Makes an <see cref="AvatarImage"/> from an uploaded file. Throws <see cref="InvalidDataException"/> if it
    /// isn't an image or is damaged or too large.
    /// </summary>
    public async Task<byte[]> CreateAvatarAsync(Stream input, CropSquare? crop, CancellationToken ct)
    {
        if (ImageMetadata.Detect(input) is null)
        {
            throw new InvalidDataException("The file is not an image.");
        }

        await _slots.WaitAsync(ct);
        try
        {
            return await Task.Run(
                () => AvatarImage.Create(input, crop) ?? throw new InvalidDataException("The image can't be decoded."),
                ct);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>
    /// Makes an <see cref="EmojiImage"/> from an uploaded file. Throws <see cref="InvalidDataException"/> if it
    /// isn't an image or is damaged or too large, and <see cref="AnimationTooLargeException"/>.
    /// </summary>
    public async Task<EmojiImage> CreateEmojiAsync(Stream input, CancellationToken ct)
    {
        await _slots.WaitAsync(ct);
        try
        {
            return await Task.Run(
                () => EmojiImage.Create(input) ?? throw new InvalidDataException("The image can't be decoded."),
                ct);
        }
        finally
        {
            _slots.Release();
        }
    }

    public void Dispose() => _slots.Dispose();
}
