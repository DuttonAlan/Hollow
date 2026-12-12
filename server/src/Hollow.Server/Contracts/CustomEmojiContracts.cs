using System.Linq.Expressions;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Contracts;

/// <summary>
/// An emoji of the server's own. Its picture is at <c>/emoji/{id}</c>, a GIF if <see cref="IsAnimated"/> and a WebP
/// otherwise.
/// </summary>
public sealed record CustomEmojiDto(Guid Id, string Name, bool IsAnimated, Guid? CreatedById, DateTimeOffset CreatedAt)
{
    public static readonly Expression<Func<CustomEmoji, CustomEmojiDto>> Projection =
        e => new CustomEmojiDto(e.Id, e.Name, e.IsAnimated, e.CreatedById, e.CreatedAt);

    public static CustomEmojiDto From(CustomEmoji e) => new(e.Id, e.Name, e.IsAnimated, e.CreatedById, e.CreatedAt);
}
