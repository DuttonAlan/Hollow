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

    private const int Quality = 80;

    /// <summary>
    /// Returns null if the image is too large or can't be decoded. Never enlarges.
    /// </summary>
    public static Thumbnail? Create(Stream image)
    {
        using var upright = UprightImage.Decode(image, (width, height) => (float)MaxEdge / Math.Max(width, height));
        if (upright is null)
        {
            return null;
        }

        using var result = SKImage.FromBitmap(upright.Bitmap);
        using var webp = result.Encode(SKEncodedImageFormat.Webp, Quality);
        return webp is null ? null : new Thumbnail(webp.ToArray(), upright.Width, upright.Height);
    }
}
