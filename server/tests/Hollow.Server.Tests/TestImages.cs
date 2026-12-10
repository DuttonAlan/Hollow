using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace Hollow.Server.Tests;

/// <summary>
/// Small images with metadata in every place a format has for it. Each piece of it contains <see cref="Secret"/>.
/// </summary>
public static class TestImages
{
    public const string Secret = "48.8584N-2.2945E";

    private static byte[] SecretBytes => Encoding.ASCII.GetBytes(Secret);

    /// <summary>
    /// Red on the left half, blue on the right.
    /// </summary>
    public static byte[] Encode(SKEncodedImageFormat format, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.Clear(SKColors.Blue);
            canvas.DrawRect(0, 0, width / 2f, height, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    public static byte[] Jpeg(int width, int height, byte orientation = 1)
    {
        var plain = Encode(SKEncodedImageFormat.Jpeg, width, height);
        return
        [
            .. plain[..2],
            .. Segment(0xE1, [.. "Exif\0\0"u8, .. Exif(orientation)]),
            .. Segment(0xE1, [.. "http://ns.adobe.com/xap/1.0/\0"u8, .. SecretBytes]),
            .. Segment(0xED, [.. "Photoshop 3.0\0"u8, .. SecretBytes]),
            .. Segment(0xFE, SecretBytes),
            .. plain[2..],
            .. SecretBytes,
        ];

        static byte[] Segment(byte marker, byte[] payload) =>
            [0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2), .. payload];
    }

    public static byte[] Png(int width, int height)
    {
        const int afterHeader = 8 + 25;
        var plain = Encode(SKEncodedImageFormat.Png, width, height);
        return
        [
            .. plain[..afterHeader],
            .. Chunk("eXIf", Exif(1)),
            .. Chunk("tEXt", [.. "Comment\0"u8, .. SecretBytes]),
            .. Chunk("iTXt", [.. "XML:com.adobe.xmp\0\0\0\0\0"u8, .. SecretBytes]),
            .. plain[afterHeader..],
            .. SecretBytes,
        ];

        static byte[] Chunk(string type, byte[] data)
        {
            byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
            var frame = new byte[body.Length + 8];
            BinaryPrimitives.WriteInt32BigEndian(frame, data.Length);
            body.CopyTo(frame, 4);
            BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(body.Length + 4), Crc32(body));
            return frame;
        }

        static uint Crc32(byte[] data)
        {
            var crc = uint.MaxValue;
            foreach (var value in data)
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc >> 1) ^ ((crc & 1) * 0xEDB88320);
                }
            }

            return ~crc;
        }
    }

    public static byte[] Webp(int width, int height, byte orientation = 1)
    {
        var plain = Encode(SKEncodedImageFormat.Webp, width, height);
        Assert.Equal("VP8 "u8, plain.AsSpan(12, 4));

        byte[] canvas = [0x0C, 0, 0, 0, (byte)(width - 1), (byte)((width - 1) >> 8), 0, (byte)(height - 1), (byte)((height - 1) >> 8), 0];
        byte[] chunks = [.. "WEBP"u8, .. Chunk("VP8X", canvas), .. plain[12..], .. Chunk("EXIF", Exif(orientation)), .. Chunk("XMP ", SecretBytes)];
        return [.. "RIFF"u8, .. LittleEndian(chunks.Length), .. chunks, .. SecretBytes];

        static byte[] Chunk(string type, byte[] data) =>
            [.. Encoding.ASCII.GetBytes(type), .. LittleEndian(data.Length), .. data, .. new byte[data.Length % 2]];
    }

    /// <summary>
    /// A 1×1 GIF with two frames that loops forever.
    /// </summary>
    public static byte[] Gif()
    {
        byte[] frame = [0x21, 0xF9, 4, 0, 10, 0, 0, 0, 0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 0x44, 1, 0];
        return
        [
            .. "GIF89a"u8, 1, 0, 1, 0, 0x80, 0, 0, 255, 0, 0, 0, 0, 255,
            0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, 3, 1, 0, 0, 0,
            0x21, 0xFE, (byte)Secret.Length, .. SecretBytes, 0,
            0x21, 0xFF, 11, .. "XMP DataXMP"u8, (byte)Secret.Length, .. SecretBytes, 0,
            .. frame, .. frame, 0x3B, .. SecretBytes,
        ];
    }

    private static byte[] LittleEndian(int value) => [(byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24)];

    // Little-endian TIFF with the camera maker (the secret) and the orientation.
    private static byte[] Exif(byte orientation) =>
    [
        .. "II"u8, 42, 0, 8, 0, 0, 0, 2, 0,
        0x0F, 0x01, 2, 0, (byte)Secret.Length, 0, 0, 0, 38, 0, 0, 0,
        0x12, 0x01, 3, 0, 1, 0, 0, 0, orientation, 0, 0, 0,
        0, 0, 0, 0,
        .. SecretBytes,
    ];
}
