namespace Hollow.Server.Contracts;

/// <summary>
/// An image sent in a conversation, with the message it came with.
/// </summary>
public sealed record GalleryImage(AttachmentDto Image, Guid MessageId, Guid AuthorId, DateTimeOffset SentAt);

/// <summary>
/// A page of a conversation's images, newest message first and in their order within a message. A page always
/// holds all images of its messages. <see cref="Users"/> are the users who sent them. With <see cref="HasMore"/>,
/// the next page comes from asking for images before the last one's message.
/// </summary>
public sealed record GalleryPage(IReadOnlyList<GalleryImage> Images, IReadOnlyList<UserDto> Users, bool HasMore);
