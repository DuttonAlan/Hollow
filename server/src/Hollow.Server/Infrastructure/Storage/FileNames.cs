using System.Text;

namespace Hollow.Server.Infrastructure.Storage;

public static class FileNames
{
    public const int MaxLength = 255;

    /// <summary>
    /// Makes a client's file name safe to store and to offer for saving: no folders, control characters or
    /// characters that reverse the text direction (which can disguise an extension), and at most
    /// <see cref="MaxLength"/> characters, keeping the extension.
    /// </summary>
    public static string Clean(string? fileName)
    {
        var name = (fileName ?? "").Split('/', '\\')[^1];
        var builder = new StringBuilder(name.Length);
        foreach (var rune in name.EnumerateRunes())
        {
            if (!Rune.IsControl(rune) && rune.Value is not (0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069)))
            {
                builder.Append(rune);
            }
        }

        name = builder.ToString().Trim();
        if (name.Length > MaxLength)
        {
            var extension = Path.GetExtension(name);
            extension = extension.Length <= 32 ? extension : "";
            var length = MaxLength - extension.Length;
            // Don't cut a surrogate pair in half.
            name = name[..(char.IsHighSurrogate(name[length - 1]) ? length - 1 : length)] + extension;
        }

        return name is "" or "." or ".." ? "file" : name;
    }
}
