using System.Buffers.Binary;

namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// A sound as 16-bit PCM WAV, mono or stereo. Reading an upload keeps only its format and samples, so other chunks,
/// such as metadata, are dropped, and the length is known from the number of samples.
/// </summary>
public sealed record WaveAudio(byte[] Content, int DurationMs)
{
    public const int MinSampleRate = 8_000;
    public const int MaxSampleRate = 48_000;

    private const int HeaderBytes = 44;

    /// <summary>
    /// Returns null unless the file is a WAV of 16-bit PCM samples with one or two channels and a sample rate from
    /// <see cref="MinSampleRate"/> to <see cref="MaxSampleRate"/>, with at least one sample.
    /// </summary>
    public static WaveAudio? Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < 12 || !file.StartsWith("RIFF"u8) || !file[8..12].SequenceEqual("WAVE"u8))
        {
            return null;
        }

        (int Channels, int SampleRate)? format = null;
        var position = 12;
        while (position + 8 <= file.Length)
        {
            var id = file.Slice(position, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice(position + 4, 4));
            var start = position + 8;
            if (size > (uint)(file.Length - start))
            {
                return null;
            }

            var body = file.Slice(start, (int)size);
            if (id.SequenceEqual("fmt "u8))
            {
                format = ReadFormat(body);
                if (format is null)
                {
                    return null;
                }
            }
            else if (id.SequenceEqual("data"u8))
            {
                return format is { } f ? Create(f.Channels, f.SampleRate, body) : null;
            }

            // Chunks are padded to an even length.
            position = start + (int)size + (int)(size & 1);
        }

        return null;
    }

    private static (int Channels, int SampleRate)? ReadFormat(ReadOnlySpan<byte> fmt)
    {
        if (fmt.Length < 16)
        {
            return null;
        }

        var encoding = BinaryPrimitives.ReadUInt16LittleEndian(fmt);
        var channels = BinaryPrimitives.ReadUInt16LittleEndian(fmt[2..]);
        var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(fmt[4..]);
        var bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(fmt[14..]);
        return encoding == 1 && channels is 1 or 2 && bitsPerSample == 16 && sampleRate is >= MinSampleRate and <= MaxSampleRate
            ? (channels, (int)sampleRate)
            : null;
    }

    private static WaveAudio? Create(int channels, int sampleRate, ReadOnlySpan<byte> samples)
    {
        var frameBytes = channels * 2;
        // A last, incomplete frame is left out.
        samples = samples[..(samples.Length - (samples.Length % frameBytes))];
        if (samples.IsEmpty)
        {
            return null;
        }

        var content = new byte[HeaderBytes + samples.Length];
        var header = content.AsSpan();
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], (uint)(content.Length - 8));
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header[22..], (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(header[24..], (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(header[28..], (uint)(sampleRate * frameBytes));
        BinaryPrimitives.WriteUInt16LittleEndian(header[32..], (ushort)frameBytes);
        BinaryPrimitives.WriteUInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteUInt32LittleEndian(header[40..], (uint)samples.Length);
        samples.CopyTo(header[HeaderBytes..]);

        var frames = (long)samples.Length / frameBytes;
        return new WaveAudio(content, (int)(frames * 1000 / sampleRate));
    }
}
