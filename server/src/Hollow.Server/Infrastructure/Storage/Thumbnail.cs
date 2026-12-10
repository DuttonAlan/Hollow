using SkiaSharp;

namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// A small WebP version of an image, and the dimensions of the original as it is shown (after its orientation
/// is applied). Animations are reduced to their first frame.
/// </summary>
public sealed record Thumbnail(byte[] Webp, int Width, int Height)
{
    /// <summary>
    /// Longest edge in pixels: twice the size clients show it at, for high-density screens.
    /// </summary>
    public const int MaxEdge = 800;

    /// <summary>
    /// Larger images aren't decoded, as a small file can claim dimensions that would fill the server's memory.
    /// </summary>
    public const long MaxPixels = 64_000_000;

    private const int Quality = 80;

    /// <summary>
    /// Returns null if the image is too large or can't be decoded. Never enlarges.
    /// </summary>
    public static Thumbnail? Create(Stream image)
    {
        // The codec owns this wrapper, which leaves the image open.
        using var codec = SKCodec.Create(new SKManagedStream(image, disposeManagedStream: false));
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0
            || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            return null;
        }

        var scale = Math.Min(1f, (float)MaxEdge / Math.Max(codec.Info.Width, codec.Info.Height));

        // JPEG and WebP can be decoded at a smaller size right away, which saves most of the memory.
        var size = codec.GetScaledDimensions(scale);
        using var srgb = SKColorSpace.CreateSrgb();
        using var decoded = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return null;
        }

        var turned = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = turned ? (codec.Info.Height, codec.Info.Width) : (codec.Info.Width, codec.Info.Height);
        var (decodedWidth, decodedHeight) = turned ? (size.Height, size.Width) : (size.Width, size.Height);

        using var target = new SKBitmap(new SKImageInfo(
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
            canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        using var result = SKImage.FromBitmap(target);
        using var webp = result.Encode(SKEncodedImageFormat.Webp, Quality);
        return webp is null ? null : new Thumbnail(webp.ToArray(), width, height);
    }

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
