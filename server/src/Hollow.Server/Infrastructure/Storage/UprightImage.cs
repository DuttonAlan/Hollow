using SkiaSharp;

namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// An image decoded at a smaller scale and turned the way it is shown, as its orientation says.
/// <see cref="Width"/> and <see cref="Height"/> are those of the original, turned the same way. Animations are
/// reduced to their first frame.
/// </summary>
internal sealed class UprightImage : IDisposable
{
    /// <summary>
    /// Larger images aren't decoded, as a small file can claim dimensions that would fill the server's memory.
    /// </summary>
    public const long MaxPixels = 64_000_000;

    private UprightImage(SKBitmap bitmap, int width, int height)
    {
        Bitmap = bitmap;
        Width = width;
        Height = height;
    }

    public SKBitmap Bitmap { get; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// <see cref="Bitmap"/>'s size divided by the original's.
    /// </summary>
    public float Scale => (float)Bitmap.Width / Width;

    /// <summary>
    /// Decodes the image at the scale <paramref name="scaleFor"/> picks from the original's upright width and
    /// height. Returns null if the image is too large or can't be decoded.
    /// </summary>
    public static UprightImage? Decode(Stream image, Func<int, int, float> scaleFor)
    {
        // The codec owns this wrapper, which leaves the image open.
        using var codec = SKCodec.Create(new SKManagedStream(image, disposeManagedStream: false));
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0
            || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            return null;
        }

        var turned = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = turned ? (codec.Info.Height, codec.Info.Width) : (codec.Info.Width, codec.Info.Height);
        var scale = Math.Clamp(scaleFor(width, height), float.Epsilon, 1f);

        // JPEG and WebP can be decoded at a smaller size right away, which saves most of the memory.
        var size = codec.GetScaledDimensions(scale);
        using var srgb = SKColorSpace.CreateSrgb();
        using var decoded = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return null;
        }

        var (decodedWidth, decodedHeight) = turned ? (size.Height, size.Width) : (size.Width, size.Height);
        var target = new SKBitmap(new SKImageInfo(
            Math.Max(1, (int)MathF.Round(width * scale)),
            Math.Max(1, (int)MathF.Round(height * scale)),
            SKColorType.Rgba8888,
            SKAlphaType.Premul,
            srgb));
        using (var canvas = new SKCanvas(target))
        {
            using var source = SKImage.FromBitmap(decoded);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)target.Width / decodedWidth, (float)target.Height / decodedHeight);
            canvas.Concat(ToUpright(codec.EncodedOrigin, size.Width, size.Height));
            canvas.DrawImage(source, 0, 0, Sampling);
        }

        return new UprightImage(target, width, height);
    }

    public static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public void Dispose() => Bitmap.Dispose();

    private static SKMatrix ToUpright(SKEncodedOrigin origin, float width, float height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
