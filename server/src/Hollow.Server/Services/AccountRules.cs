using System.Text.RegularExpressions;

namespace Hollow.Server.Services;

/// <summary>
/// Validation for usernames, display names and passwords. Errors are keyed by request field.
/// </summary>
public static partial class AccountRules
{
    public const int UsernameMinLength = 3;
    public const int UsernameMaxLength = 32;
    public const int DisplayNameMaxLength = 64;
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 256;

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

        if (displayName.Length is 0 or > DisplayNameMaxLength)
        {
            errors["displayName"] = [$"Use 1–{DisplayNameMaxLength} characters."];
        }

        if (password is null || password.Length is < PasswordMinLength or > PasswordMaxLength)
        {
            errors["password"] = [$"Use at least {PasswordMinLength} characters."];
        }

        return errors;
    }

    [GeneratedRegex("^[a-z0-9._-]+$")]
    private static partial Regex UsernamePattern();
}
