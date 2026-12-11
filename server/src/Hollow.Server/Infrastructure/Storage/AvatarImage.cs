using SkiaSharp;

namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// A square of an image in pixels, after its orientation is applied.
/// </summary>
public readonly record struct CropSquare(int X, int Y, int Size);

/// <summary>
/// Profile and group pictures: a square cut from an uploaded image, as WebP. Re-encoding leaves the original's
/// metadata behind.
/// </summary>
public static class AvatarImage
{
    /// <summary>
    /// Edge in pixels: twice the largest size clients show it at, for high-density screens.
    /// </summary>
    public const int Edge = 256;

    private const int Quality = 85;

    /// <summary>
    /// Cuts the square out of the image, or the largest one in its middle. A square that reaches past the image
    /// is moved and shrunk to fit. Returns null if the image is too large or can't be decoded. Never enlarges.
    /// </summary>
    public static byte[]? Create(Stream image, CropSquare? crop)
    {
        var square = default(CropSquare);
        using var upright = UprightImage.Decode(image, (width, height) =>
        {
            square = Fit(crop, width, height);
            return (float)Edge / square.Size;
        });
        if (upright is null)
        {
            return null;
        }

        var scale = upright.Scale;
        var edge = Math.Min(Edge, square.Size);
        using var target = new SKBitmap(new SKImageInfo(edge, edge, SKColorType.Rgba8888, SKAlphaType.Premul, upright.Bitmap.ColorSpace));
        using (var canvas = new SKCanvas(target))
        {
            using var source = SKImage.FromBitmap(upright.Bitmap);
            canvas.Clear(SKColors.Transparent);
            canvas.DrawImage(
                source,
                SKRect.Create(square.X * scale, square.Y * scale, square.Size * scale, square.Size * scale),
                SKRect.Create(0, 0, edge, edge),
                UprightImage.Sampling);
        }

        using var result = SKImage.FromBitmap(target);
        using var webp = result.Encode(SKEncodedImageFormat.Webp, Quality);
        return webp?.ToArray();
    }

    internal static CropSquare Fit(CropSquare? crop, int width, int height)
    {
        var largest = Math.Min(width, height);
        if (crop is not { } c)
        {
            return new CropSquare((width - largest) / 2, (height - largest) / 2, largest);
        }

        var size = Math.Clamp(c.Size, 1, largest);
        return new CropSquare(Math.Clamp(c.X, 0, width - size), Math.Clamp(c.Y, 0, height - size), size);
    }
}
