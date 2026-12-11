namespace Hollow.Server.Contracts;

/// <summary>
/// A square of an uploaded picture to keep, in pixels of the picture as it is shown (after its orientation is
/// applied). Without one, the largest square in the middle is kept.
/// </summary>
public sealed record AvatarCrop(int? CropX, int? CropY, int? CropSize);
