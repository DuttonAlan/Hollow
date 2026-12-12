using SkiaSharp;

namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// The picture of a custom emoji. A still image is made at most <see cref="Edge"/> pixels wide and high, keeping its
/// proportions, as WebP, which leaves the original's metadata behind. A GIF with several frames keeps them: it is
/// stored as it was uploaded, without its metadata, if it is no larger than <see cref="MaxAnimatedBytes"/> and
/// <see cref="MaxAnimatedEdge"/> pixels on each side.
/// </summary>
public sealed record EmojiImage(byte[] Content, bool IsAnimated)
{
    /// <summary>
    /// Several times the size clients show it at in messages, so it stays sharp when shown larger.
    /// </summary>
    public const int Edge = 128;

    public const int MaxAnimatedEdge = 256;

    public const int MaxAnimatedBytes = 256 * 1024;

    private const int Quality = 90;

    /// <summary>
    /// Returns null if the file isn't an image that can be decoded. Throws <see cref="AnimationTooLargeException"/>
    /// for an animation that is too large and <see cref="InvalidDataException"/> for a damaged one.
    /// </summary>
    public static EmojiImage? Create(Stream image)
    {
        var format = ImageMetadata.Detect(image);
        if (format is null)
        {
            return null;
        }

        if (format == ImageFormat.Gif && Animation(image) is { } animation)
        {
            return animation;
        }

        using var upright = UprightImage.Decode(image, (width, height) => (float)Edge / Math.Max(width, height));
        if (upright is null)
        {
            return null;
        }

        using var still = SKImage.FromBitmap(upright.Bitmap);
        using var webp = still.Encode(SKEncodedImageFormat.Webp, Quality);
        return webp is null ? null : new EmojiImage(webp.ToArray(), IsAnimated: false);
    }

    /// <summary>
    /// The GIF without its metadata if it has several frames, or null. Leaves the stream at its start.
    /// </summary>
    private static EmojiImage? Animation(Stream gif)
    {
        int frames, width, height;
        // The codec owns this wrapper, which leaves the image open.
        using (var codec = SKCodec.Create(new SKManagedStream(gif, disposeManagedStream: false)))
        {
            (frames, width, height) = codec is null ? (0, 0, 0) : (codec.FrameCount, codec.Info.Width, codec.Info.Height);
        }

        gif.Position = 0;
        if (frames < 2)
        {
            return null;
        }

        if (gif.Length > MaxAnimatedBytes || width > MaxAnimatedEdge || height > MaxAnimatedEdge)
        {
            throw new AnimationTooLargeException();
        }

        using var stripped = new MemoryStream();
        ImageMetadata.Strip(gif, stripped, ImageFormat.Gif);
        return new EmojiImage(stripped.ToArray(), IsAnimated: true);
    }
}

/// <summary>
/// An animated emoji is over <see cref="EmojiImage.MaxAnimatedBytes"/> or <see cref="EmojiImage.MaxAnimatedEdge"/>.
/// </summary>
public sealed class AnimationTooLargeException() : Exception("The animation is too large.");
