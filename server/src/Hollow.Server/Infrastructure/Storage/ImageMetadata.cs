using System.Buffers.Binary;

namespace Hollow.Server.Infrastructure.Storage;

public enum ImageFormat
{
    Jpeg,
    Png,
    Gif,
    Webp,
}

/// <summary>
/// Removes metadata such as EXIF (camera, time, GPS position), XMP, IPTC and comments from image files without
/// touching the pixels. Only blocks known to matter for showing the image are copied, so unknown ones and
/// anything appended after the end of the image are dropped too. The orientation of a photo is the one EXIF
/// value that is kept, as it would be shown turned otherwise.
/// </summary>
public static class ImageMetadata
{
    private const int MaxExifBytes = 1024 * 1024;

    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> ExifPrefix => "Exif\0\0"u8;

    /// <summary>
    /// Recognizes the format by the file's first bytes, or returns null. Leaves the stream at its start.
    /// </summary>
    public static ImageFormat? Detect(Stream input)
    {
        Span<byte> start = stackalloc byte[12];
        var read = input.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        input.Position = 0;
        start = start[..read];

        if (start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return ImageFormat.Jpeg;
        }

        if (start.StartsWith(PngSignature))
        {
            return ImageFormat.Png;
        }

        if (start.StartsWith("GIF87a"u8) || start.StartsWith("GIF89a"u8))
        {
            return ImageFormat.Gif;
        }

        return read == 12 && start.StartsWith("RIFF"u8) && start[8..].SequenceEqual("WEBP"u8) ? ImageFormat.Webp : null;
    }

    /// <summary>
    /// Copies the image without its metadata to an empty, seekable stream. Throws <see cref="InvalidDataException"/>
    /// if the file is damaged.
    /// </summary>
    public static void Strip(Stream input, Stream output, ImageFormat format)
    {
        try
        {
            switch (format)
            {
                case ImageFormat.Jpeg:
                    StripJpeg(input, output);
                    break;
                case ImageFormat.Png:
                    StripPng(input, output);
                    break;
                case ImageFormat.Gif:
                    StripGif(input, output);
                    break;
                case ImageFormat.Webp:
                    StripWebp(input, output);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(format));
            }
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("The image ends too early.", ex);
        }
    }

    // JPEG: segments of FF <marker> <length> <payload>; compressed data follows each start of scan (SOS).
    private static void StripJpeg(Stream input, Stream output)
    {
        const byte endOfImage = 0xD9;
        const byte startOfScan = 0xDA;

        output.Write(ReadBytes(input, 2));
        var marker = ReadJpegMarker(input);
        while (marker != endOfImage)
        {
            if (marker is 0x01 or (>= 0xD0 and <= 0xD7))
            {
                // Markers without a payload.
                output.Write([0xFF, marker]);
                marker = ReadJpegMarker(input);
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(ReadBytes(input, 2));
            if (length < 2)
            {
                throw new InvalidDataException("A JPEG segment has an invalid length.");
            }

            var payload = JpegPayloadToKeep(marker, ReadBytes(input, length - 2));
            if (payload is not null)
            {
                output.Write([0xFF, marker]);
                WriteUInt16BigEndian(output, (ushort)(payload.Length + 2));
                output.Write(payload);
            }

            marker = marker == startOfScan ? CopyJpegScan(input, output) : ReadJpegMarker(input);
        }

        output.Write([0xFF, endOfImage]);

        static byte ReadJpegMarker(Stream input)
        {
            // Skip stray bytes before the FF and fill bytes after it, as decoders do.
            while (true)
            {
                while (ReadByte(input) != 0xFF)
                {
                }

                byte marker;
                do
                {
                    marker = ReadByte(input);
                }
                while (marker == 0xFF);

                if (marker != 0)
                {
                    return marker;
                }
            }
        }

        // Returns the marker after the scan. A file cut off inside its last scan still shows, so that's its end.
        static byte CopyJpegScan(Stream input, Stream output)
        {
            while (true)
            {
                var value = input.ReadByte();
                if (value == 0xFF)
                {
                    do
                    {
                        value = input.ReadByte();
                    }
                    while (value == 0xFF);

                    if (value is 0x00 or (>= 0xD0 and <= 0xD7))
                    {
                        output.Write([0xFF, (byte)value]);
                        continue;
                    }

                    return value < 0 ? endOfImage : (byte)value;
                }

                if (value < 0)
                {
                    return endOfImage;
                }

                output.WriteByte((byte)value);
            }
        }
    }

    private static byte[]? JpegPayloadToKeep(byte marker, byte[] payload)
    {
        switch (marker)
        {
            case 0xE0:
                // JFIF header, without its embedded preview.
                return payload.Length >= 14 && payload.AsSpan().StartsWith("JFIF\0"u8) ? [.. payload[..12], 0, 0] : null;
            case 0xE1:
                return payload.AsSpan().StartsWith(ExifPrefix) && OrientationOnly(payload.AsSpan(ExifPrefix.Length)) is { } tiff
                    ? [.. ExifPrefix, .. tiff]
                    : null;
            case 0xE2:
                return payload.AsSpan().StartsWith("ICC_PROFILE\0"u8) ? payload : null;
            case 0xEE:
                // How the colors are encoded.
                return payload.AsSpan().StartsWith("Adobe"u8) ? payload : null;
            case (>= 0xE3 and <= 0xEF) or 0xFE:
                // Other application data and comments.
                return null;
            default:
                return payload;
        }
    }

    // PNG: chunks of <length> <type> <data> <crc>.
    private static void StripPng(Stream input, Stream output)
    {
        output.Write(ReadBytes(input, PngSignature.Length));
        while (true)
        {
            var header = ReadBytes(input, 8);
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = header.AsSpan(4);

            if (type.SequenceEqual("eXIf"u8) && length <= MaxExifBytes)
            {
                var orientation = OrientationOnly(ReadBytes(input, (int)length));
                Skip(input, 4);
                if (orientation is not null)
                {
                    WritePngChunk(output, "eXIf"u8, orientation);
                }
            }
            else if (IsPngChunkToKeep(type))
            {
                output.Write(header);
                Copy(input, output, length + 4L);
                if (type.SequenceEqual("IEND"u8))
                {
                    return;
                }
            }
            else
            {
                Skip(input, length + 4L);
            }
        }
    }

    private static bool IsPngChunkToKeep(ReadOnlySpan<byte> type)
    {
        // An upper-case first letter marks chunks a decoder can't do without.
        var critical = (type[0] & 0x20) == 0;
        return critical
            || type.SequenceEqual("tRNS"u8) || type.SequenceEqual("bKGD"u8) || type.SequenceEqual("pHYs"u8)
            || type.SequenceEqual("gAMA"u8) || type.SequenceEqual("cHRM"u8) || type.SequenceEqual("sRGB"u8)
            || type.SequenceEqual("iCCP"u8) || type.SequenceEqual("sBIT"u8) || type.SequenceEqual("cICP"u8)
            || type.SequenceEqual("mDCV"u8) || type.SequenceEqual("cLLI"u8)
            || type.SequenceEqual("acTL"u8) || type.SequenceEqual("fcTL"u8) || type.SequenceEqual("fdAT"u8);
    }

    private static void WritePngChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        byte[] typeAndData = [.. type, .. data];
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)data.Length);
        output.Write(number);
        output.Write(typeAndData);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(typeAndData));
        output.Write(number);
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }

    // GIF: a header and color table, then blocks whose data is split into length-prefixed sub-blocks.
    private static void StripGif(Stream input, Stream output)
    {
        const byte extension = 0x21;
        const byte image = 0x2C;
        const byte trailer = 0x3B;

        var header = ReadBytes(input, 13);
        output.Write(header);
        CopyColorTable(header[10]);

        while (true)
        {
            // Some writers leave out the trailer.
            var introducer = input.ReadByte();
            switch (introducer)
            {
                case trailer or < 0:
                    output.WriteByte(trailer);
                    return;
                case image:
                    var descriptor = ReadBytes(input, 9);
                    output.WriteByte(image);
                    output.Write(descriptor);
                    CopyColorTable(descriptor[8]);
                    output.WriteByte(ReadByte(input));
                    SubBlocks(keep: true);
                    break;
                case extension:
                    StripExtension();
                    break;
                default:
                    throw new InvalidDataException("Unknown GIF block.");
            }
        }

        void CopyColorTable(byte flags)
        {
            if ((flags & 0x80) != 0)
            {
                Copy(input, output, 3L << ((flags & 0x07) + 1));
            }
        }

        void StripExtension()
        {
            const byte graphicControl = 0xF9;
            const byte plainText = 0x01;
            const byte application = 0xFF;

            var label = ReadByte(input);
            var size = ReadByte(input);
            var first = ReadBytes(input, size);
            var keep = label is graphicControl or plainText
                // Looping and color profile; other application data includes XMP.
                || (label == application
                    && (first.AsSpan().SequenceEqual("NETSCAPE2.0"u8)
                        || first.AsSpan().SequenceEqual("ANIMEXTS1.0"u8)
                        || first.AsSpan().SequenceEqual("ICCRGBG1012"u8)));
            if (keep)
            {
                output.Write([extension, label, size]);
                output.Write(first);
            }

            if (size > 0)
            {
                SubBlocks(keep);
            }
        }

        void SubBlocks(bool keep)
        {
            byte size;
            do
            {
                size = ReadByte(input);
                var data = ReadBytes(input, size);
                if (keep)
                {
                    output.WriteByte(size);
                    output.Write(data);
                }
            }
            while (size > 0);
        }
    }

    // WebP: a RIFF container of <type> <length> <data>, padded to even lengths.
    private static void StripWebp(Stream input, Stream output)
    {
        const byte exifFlag = 0x08;
        const byte xmpFlag = 0x04;

        var riff = ReadBytes(input, 12);
        var end = Math.Min(input.Length, 8L + BinaryPrimitives.ReadUInt32LittleEndian(riff.AsSpan(4)));
        output.Write(riff);

        byte flags = 0;
        long? flagsPosition = null;
        while (input.Position + 8 <= end)
        {
            var header = ReadBytes(input, 8);
            var type = header.AsSpan(0, 4);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));

            if (type.SequenceEqual("VP8X"u8) && length > 0)
            {
                output.Write(header);
                flagsPosition = output.Position;
                flags = (byte)(ReadByte(input) & ~(exifFlag | xmpFlag));
                output.WriteByte(flags);
                Copy(input, output, length - 1);
                CopyPadding(keep: true);
            }
            else if (type.SequenceEqual("EXIF"u8) && length <= MaxExifBytes)
            {
                ReadOnlySpan<byte> exif = ReadBytes(input, (int)length);
                CopyPadding(keep: false);
                if (flagsPosition is not null
                    && OrientationOnly(exif.StartsWith(ExifPrefix) ? exif[ExifPrefix.Length..] : exif) is { } orientation)
                {
                    flags |= exifFlag;
                    output.Write("EXIF"u8);
                    WriteUInt32LittleEndian(output, (uint)orientation.Length);
                    output.Write(orientation);
                }
            }
            else if (type.SequenceEqual("VP8 "u8) || type.SequenceEqual("VP8L"u8) || type.SequenceEqual("ALPH"u8)
                || type.SequenceEqual("ANIM"u8) || type.SequenceEqual("ANMF"u8) || type.SequenceEqual("ICCP"u8))
            {
                output.Write(header);
                Copy(input, output, length);
                CopyPadding(keep: true);
            }
            else
            {
                Skip(input, length);
                CopyPadding(keep: false);
            }

            void CopyPadding(bool keep)
            {
                if (length % 2 == 0)
                {
                    return;
                }

                // Some writers leave out the padding at the very end.
                _ = input.ReadByte();
                if (keep)
                {
                    output.WriteByte(0);
                }
            }
        }

        output.Position = 4;
        WriteUInt32LittleEndian(output, (uint)(output.Length - 8));
        if (flagsPosition is { } position)
        {
            output.Position = position;
            output.WriteByte(flags);
        }

        output.Position = output.Length;
    }

    /// <summary>
    /// A new EXIF block with nothing but the orientation from the given one, or null if the image is upright.
    /// </summary>
    private static byte[]? OrientationOnly(ReadOnlySpan<byte> tiff)
    {
        var orientation = ReadOrientation(tiff);
        return orientation is > 1 and <= 8
            ?
            [
                (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, // Big-endian TIFF, first directory at 8
                0, 1, // One entry:
                0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, // Orientation, one 16-bit number
                0, 0, 0, 0, // No further directory
            ]
            : null;
    }

    private static int ReadOrientation(ReadOnlySpan<byte> tiff)
    {
        const int entrySize = 12;

        if (tiff.Length < 8 || !(tiff.StartsWith("II"u8) || tiff.StartsWith("MM"u8)))
        {
            return 1;
        }

        var littleEndian = tiff[0] == 'I';
        var directory = littleEndian
            ? BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..])
            : BinaryPrimitives.ReadUInt32BigEndian(tiff[4..]);
        if (directory > tiff.Length - 2)
        {
            return 1;
        }

        var count = ReadNumber(tiff[(int)directory..]);
        var entries = tiff[((int)directory + 2)..];
        for (var i = 0; i < count && entries.Length >= entrySize; i++)
        {
            if (ReadNumber(entries) == 0x0112)
            {
                return ReadNumber(entries[8..]);
            }

            entries = entries[entrySize..];
        }

        return 1;

        ushort ReadNumber(ReadOnlySpan<byte> data) => littleEndian
            ? BinaryPrimitives.ReadUInt16LittleEndian(data)
            : BinaryPrimitives.ReadUInt16BigEndian(data);
    }

    private static byte ReadByte(Stream input)
    {
        var value = input.ReadByte();
        return value >= 0 ? (byte)value : throw new EndOfStreamException();
    }

    private static byte[] ReadBytes(Stream input, int count)
    {
        if (count > input.Length - input.Position)
        {
            throw new EndOfStreamException();
        }

        var bytes = new byte[count];
        input.ReadExactly(bytes);
        return bytes;
    }

    private static void Copy(Stream input, Stream output, long count)
    {
        var buffer = new byte[(int)Math.Min(count, 64 * 1024)];
        while (count > 0)
        {
            var part = buffer.AsSpan(0, (int)Math.Min(count, buffer.Length));
            input.ReadExactly(part);
            output.Write(part);
            count -= part.Length;
        }
    }

    private static void Skip(Stream input, long count)
    {
        if (count > input.Length - input.Position)
        {
            throw new EndOfStreamException();
        }

        input.Position += count;
    }

    private static void WriteUInt16BigEndian(Stream output, ushort value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, value);
        output.Write(bytes);
    }

    private static void WriteUInt32LittleEndian(Stream output, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        output.Write(bytes);
    }
}
