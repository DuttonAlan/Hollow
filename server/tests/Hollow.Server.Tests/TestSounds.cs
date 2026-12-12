using System.Buffers.Binary;
using System.Text;

namespace Hollow.Server.Tests;

/// <summary>
/// WAV files of a quiet tone, with a metadata chunk that contains <see cref="TestImages.Secret"/> before the samples.
/// </summary>
public static class TestSounds
{
    public static byte[] Wav(double seconds, int sampleRate = 24_000, int channels = 1, int bitsPerSample = 16, int encoding = 1)
    {
        var frameBytes = channels * bitsPerSample / 8;
        var samples = new byte[(int)(seconds * sampleRate) * frameBytes];
        for (var i = 0; i + 1 < samples.Length; i += 2)
        {
            BinaryPrimitives.WriteInt16LittleEndian(samples.AsSpan(i), (short)(1000 * Math.Sin(i / 20.0)));
        }

        var fmt = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(fmt, (ushort)encoding);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(2), (ushort)channels);
        BinaryPrimitives.WriteUInt32LittleEndian(fmt.AsSpan(4), (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(fmt.AsSpan(8), (uint)(sampleRate * frameBytes));
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(12), (ushort)frameBytes);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(14), (ushort)bitsPerSample);

        // An odd length, so the chunk after it starts after a padding byte.
        byte[] list = [.. "INFOICMT"u8, .. Size(TestImages.Secret.Length + 1), .. Encoding.ASCII.GetBytes(TestImages.Secret + "!")];
        byte[] body = [.. "WAVE"u8, .. Chunk("fmt ", fmt), .. Chunk("LIST", list), .. Chunk("data", samples)];
        return [.. "RIFF"u8, .. Size(body.Length), .. body];

        static byte[] Chunk(string id, byte[] data) =>
            [.. Encoding.ASCII.GetBytes(id), .. Size(data.Length), .. data, .. new byte[data.Length % 2]];

        static byte[] Size(int value)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)value);
            return bytes;
        }
    }
}
