using System.Text.RegularExpressions;

namespace Hollow.Server.Services;

/// <summary>
/// Validation for usernames, display names, passwords and statuses. Errors are keyed by request field.
/// </summary>
public static partial class AccountRules
{
    public const int UsernameMinLength = 3;
    public const int UsernameMaxLength = 32;
    public const int DisplayNameMaxLength = 64;
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 256;
    public const int StatusTextMaxLength = 128;

    /// <summary>
    /// How many colors there are for the background of a user's initial. Clients have the colors.
    /// </summary>
    public const int AvatarColors = 8;

    /// <summary>
    /// Room for the longest emoji sequences, such as flags and families.
    /// </summary>
    public const int StatusEmojiMaxLength = 32;

    /// <summary>
    /// Usernames are stored and compared lower-case.
    /// </summary>
    public static string NormalizeUsername(string? username) => (username ?? "").Trim().ToLowerInvariant();

    public static Dictionary<string, string[]> Validate(string username, string displayName, string? password)
    {
        var errors = new Dictionary<string, string[]>();

        if (username.Length is < UsernameMinLength or > UsernameMaxLength || !UsernamePattern().IsMatch(username))
        {
            errors["username"] = [$"Use {UsernameMinLength}–{UsernameMaxLength} letters, digits, '.', '_' or '-'."];
        }

        if (DisplayNameError(displayName) is { } displayNameError)
        {
            errors["displayName"] = [displayNameError];
        }

        if (PasswordError(password) is { } passwordError)
        {
            errors["password"] = [passwordError];
        }

        return errors;
    }

    public static string? DisplayNameError(string displayName) =>
        displayName.Length is 0 or > DisplayNameMaxLength ? $"Use 1–{DisplayNameMaxLength} characters." : null;

    public static string? PasswordError(string? password) =>
        password is null || password.Length is < PasswordMinLength or > PasswordMaxLength
            ? $"Use at least {PasswordMinLength} characters."
            : null;

    [GeneratedRegex("^[a-z0-9._-]+$")]
    private static partial Regex UsernamePattern();
}
