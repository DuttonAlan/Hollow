namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// Prepares uploaded images: removes their metadata and makes a thumbnail. Only a few at a time, as decoding
/// takes a lot of memory.
/// </summary>
public sealed class ImageProcessor : IDisposable
{
    private readonly SemaphoreSlim _slots = new(2);

    /// <summary>
    /// Writes the image without metadata to <paramref name="output"/>, leaving it at its start, and closes the input.
    /// Returns null if no
    /// thumbnail can be made. Throws <see cref="InvalidDataException"/> if the file is damaged.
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

    public void Dispose() => _slots.Dispose();
}
