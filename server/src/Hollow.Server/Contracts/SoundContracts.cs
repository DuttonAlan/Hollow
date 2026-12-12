using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// A sound of the soundboard. Its audio is at <c>/sounds/{id}</c>, as 16-bit PCM WAV.
/// </summary>
public sealed record SoundDto(Guid Id, string Name, string? Emoji, int DurationMs, Guid? CreatedById, DateTimeOffset CreatedAt)
{
    public static readonly Expression<Func<Sound, SoundDto>> Projection =
        s => new SoundDto(s.Id, s.Name, s.Emoji, s.DurationMs, s.CreatedById, s.CreatedAt);

    public static SoundDto From(Sound s) => new(s.Id, s.Name, s.Emoji, s.DurationMs, s.CreatedById, s.CreatedAt);
}
