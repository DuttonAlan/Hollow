using System.Text;
using Hollow.Server.Infrastructure.Storage;
using SkiaSharp;

namespace Hollow.Server.Tests;

public sealed class ImageMetadataTests
{
    public static TheoryData<string, byte[]> ImagesWithMetadata => new()
    {
        { "jpeg", TestImages.Jpeg(64, 48) },
        { "png", TestImages.Png(64, 48) },
        { "webp", TestImages.Webp(64, 48) },
        { "gif", TestImages.Gif() },
    };

    [Theory]
    [MemberData(nameof(ImagesWithMetadata))]
    public void Removes_all_metadata_and_keeps_the_pixels(string format, byte[] original)
    {
        Assert.Contains(TestImages.Secret, Encoding.Latin1.GetString(original), StringComparison.Ordinal);

        var stripped = Strip(original);

        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(stripped), StringComparison.Ordinal);
        Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(stripped), StringComparison.OrdinalIgnoreCase);
        using var before = SKBitmap.Decode(original);
        using var after = SKBitmap.Decode(stripped);
        Assert.True(before.Bytes.AsSpan().SequenceEqual(after.Bytes), $"The {format} looks different.");
        Assert.Equal(stripped, Strip(stripped));
    }

    [Fact]
    public void Keeps_animations()
    {
        using var codec = SKCodec.Create(new MemoryStream(Strip(TestImages.Gif())));

        Assert.Equal(2, codec.FrameCount);
        Assert.Equal(-1, codec.RepetitionCount);
    }

    [Theory]
    [InlineData("jpeg")]
    [InlineData("webp")]
    public void Keeps_only_the_orientation_of_turned_photos(string format)
    {
        // 6: the camera was turned, so the image has to be rotated by 90° clockwise.
        var stripped = Strip(format == "jpeg" ? TestImages.Jpeg(64, 48, orientation: 6) : TestImages.Webp(64, 48, orientation: 6));

        Assert.DoesNotContain(TestImages.Secret, Encoding.Latin1.GetString(stripped), StringComparison.Ordinal);
        using var codec = SKCodec.Create(new MemoryStream(stripped));
        Assert.Equal(SKEncodedOrigin.RightTop, codec.EncodedOrigin);
    }

    [Fact]
    public void Thumbnails_are_small_and_upright()
    {
        using var image = new MemoryStream(TestImages.Jpeg(2000, 1000, orientation: 6));

        var thumbnail = Thumbnail.Create(image)!;

        Assert.Equal((1000, 2000), (thumbnail.Width, thumbnail.Height));
        using var bitmap = SKBitmap.Decode(thumbnail.Webp);
        Assert.Equal((400, 800), (bitmap.Width, bitmap.Height));
        // Left (red) is on top after turning clockwise.
        Assert.True(bitmap.GetPixel(200, 100) is { Red: > 200, Blue: < 50 });
        Assert.True(bitmap.GetPixel(200, 700) is { Red: < 50, Blue: > 200 });
    }

    [Fact]
    public void Small_images_are_not_enlarged()
    {
        using var image = new MemoryStream(TestImages.Png(30, 20));

        using var bitmap = SKBitmap.Decode(Thumbnail.Create(image)!.Webp);

        Assert.Equal((30, 20), (bitmap.Width, bitmap.Height));
    }

    /// <summary>
    /// Whatever the bytes are, the result is either a clean file or an <see cref="InvalidDataException"/>.
    /// </summary>
    [Theory]
    [MemberData(nameof(ImagesWithMetadata))]
    public void Damaged_files_never_crash(string format, byte[] original)
    {
        var random = new Random(format.Length);
        for (var i = 0; i < 2000; i++)
        {
            var damaged = original[..random.Next(13, original.Length + 1)];
            for (var n = 0; n < 3; n++)
            {
                damaged[random.Next(12, damaged.Length)] = (byte)random.Next(256);
            }

            try
            {
                Strip(damaged);
            }
            catch (InvalidDataException)
            {
            }
        }
    }

    private static byte[] Strip(byte[] image)
    {
        using var input = new MemoryStream(image);
        using var output = new MemoryStream();
        ImageMetadata.Strip(input, output, ImageMetadata.Detect(input)!.Value);
        return output.ToArray();
    }
}
