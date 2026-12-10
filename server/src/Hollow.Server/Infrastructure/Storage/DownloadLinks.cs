using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.Storage;

/// <summary>
/// Signed, short-lived links to one file. Saving a file is left to the webview, whose downloads can't carry an
/// access token. The key is derived from <c>Auth:SigningKey</c>, so a signature can never pass as a token.
/// </summary>
public sealed class DownloadLinks(IOptions<AuthOptions> auth)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    private readonly byte[] _key = HKDF.DeriveKey(
        HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(auth.Value.SigningKey), 32, info: "hollow attachment links"u8.ToArray());

    public DownloadLinkDto Create(Guid attachmentId) => Create(attachmentId, DateTimeOffset.UtcNow + Lifetime);

    internal DownloadLinkDto Create(Guid attachmentId, DateTimeOffset expiresAt)
    {
        var expires = expiresAt.ToUnixTimeSeconds();
        var signature = Base64Url.EncodeToString(Sign(attachmentId, expires));
        return new DownloadLinkDto(
            string.Create(CultureInfo.InvariantCulture, $"/attachments/{attachmentId}/download?expires={expires}&signature={signature}"),
            DateTimeOffset.FromUnixTimeSeconds(expires));
    }

    public bool IsValid(Guid attachmentId, long expires, string signature) =>
        expires > DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Base64Url.EncodeToString(Sign(attachmentId, expires))),
            Encoding.UTF8.GetBytes(signature));

    private byte[] Sign(Guid attachmentId, long expires) =>
        HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{attachmentId}:{expires}")));
}
