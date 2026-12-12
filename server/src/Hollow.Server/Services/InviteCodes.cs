using System.Security.Cryptography;
using Hollow.Server.Infrastructure.Data.Entities;

namespace Hollow.Server.Services;

/// <summary>
/// Invite codes look like <c>K7QF-M2XA-9PRT</c>: 12 characters (~59 bits) without look-alikes such as 0/O and 1/I/L.
/// </summary>
public static class InviteCodes
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int Length = 12;

    public static string New() => Format(RandomNumberGenerator.GetString(Alphabet, Length));

    /// <summary>
    /// Accepts codes typed in any case, with or without dashes and spaces.
    /// </summary>
    public static string Normalize(string? code)
    {
        var chars = (code ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray();
        return chars.Length == Length ? Format(new string(chars)) : new string(chars);
    }

    /// <summary>
    /// Whether a normalized code has the shape of one this server gives out. Says nothing about whether it exists.
    /// </summary>
    public static bool IsWellFormed(string code) =>
        code.Length == Length + 2
        && code[4] == '-'
        && code[9] == '-'
        && code.Where(c => c != '-').All(c => Alphabet.Contains(c, StringComparison.Ordinal));

    private static string Format(string raw) => $"{raw[..4]}-{raw[4..8]}-{raw[8..]}";
}
