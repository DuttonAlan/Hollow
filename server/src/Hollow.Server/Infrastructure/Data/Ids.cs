using System.Buffers.Binary;

namespace Hollow.Server.Infrastructure.Data;

/// <summary>
/// All entity IDs are UUIDv7: time-ordered, so sorting by ID sorts by creation time.
/// Message pagination relies on this.
/// </summary>
/// <remarks>
/// <see cref="Guid.CreateVersion7()"/> only has millisecond precision and fills the rest with random bits,
/// so two IDs from the same millisecond can come out of order. This generator is monotonic within the
/// process (RFC 9562 §6.2): if a new ID is not greater than the previous one, it uses previous + 1.
/// Ordering is in big-endian byte order, which is how Postgres compares uuid values.
/// </remarks>
public static class Ids
{
    private static readonly Lock Gate = new();
    private static UInt128 _last;

    public static Guid New()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.CreateVersion7().TryWriteBytes(bytes, bigEndian: true, out _);
        var candidate = BinaryPrimitives.ReadUInt128BigEndian(bytes);

        lock (Gate)
        {
            // Carry from +1 only reaches the version/variant bits after ~2^62 IDs in one millisecond.
            _last = candidate > _last ? candidate : _last + 1;
            BinaryPrimitives.WriteUInt128BigEndian(bytes, _last);
        }

        return new Guid(bytes, bigEndian: true);
    }
}
