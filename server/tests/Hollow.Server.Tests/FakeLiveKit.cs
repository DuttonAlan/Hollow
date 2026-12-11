using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Hollow.Server.Tests;

/// <summary>
/// Answers the server's calls to LiveKit from the rooms set here, in LiveKit's JSON format, and signs webhooks like
/// LiveKit does. The secret is as short as the one of LiveKit's dev mode.
/// </summary>
public sealed class FakeLiveKit : HttpMessageHandler
{
    public const string Url = "ws://livekit.test:7880";
    public const string ApiKey = "devkey";
    public const string ApiSecret = "secret";

    public ConcurrentDictionary<string, List<(Guid UserId, string Sid)>> Rooms { get; } = new();

    /// <summary>
    /// The screen each participant shares: track SID by participant SID.
    /// </summary>
    public ConcurrentDictionary<string, string> Screens { get; } = new();

    public ConcurrentQueue<(string Room, string Identity)> Removed { get; } = new();

    /// <summary>
    /// Runs while the server waits for the list of rooms.
    /// </summary>
    public Func<Task>? OnListRooms { get; set; }

    public static HttpRequestMessage Webhook(string body, string? token = null)
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        content.Headers.ContentType = new("application/webhook+json");
        var request = new HttpRequestMessage(HttpMethod.Post, "/livekit/webhook") { Content = content };
        request.Headers.TryAddWithoutValidation("Authorization", token ?? SignWebhook(body));
        return request;
    }

    public static string Participant(string type, Guid conversationId, Guid userId, string sid) =>
        $$$"""
        {"event":"{{{type}}}","id":"EV_1","createdAt":"1765432100",
         "room":{"sid":"RM_1","name":"{{{conversationId}}}","creationTime":"1765432100"},
         "participant":{"sid":"{{{sid}}}","identity":"{{{userId}}}","state":"ACTIVE","joinedAt":"1765432100"}}
        """;

    /// <summary>
    /// A <c>track_published</c> or <c>track_unpublished</c> webhook. <paramref name="source"/> is LiveKit's name for it.
    /// </summary>
    public static string Track(
        string type, Guid conversationId, Guid userId, string sid, string trackSid, string source = "SCREEN_SHARE") =>
        $$$"""
        {"event":"{{{type}}}","id":"EV_1","createdAt":"1765432100",
         "room":{"sid":"RM_1","name":"{{{conversationId}}}","creationTime":"1765432100"},
         "participant":{"sid":"{{{sid}}}","identity":"{{{userId}}}","state":"ACTIVE","joinedAt":"1765432100"},
         "track":{"sid":"{{{trackSid}}}","type":"{{{(source == "SCREEN_SHARE" ? "VIDEO" : "AUDIO")}}}","source":"{{{source}}}"}}
        """;

    public static string SignWebhook(string body, string secret = ApiSecret, int expiresInSeconds = 300)
    {
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(body)));
        return Sign(new { iss = ApiKey, nbf = 0, exp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + expiresInSeconds, sha256 = hash }, secret);
    }

    /// <summary>
    /// Checks the signature by hand, as LiveKit does, and returns the claims.
    /// </summary>
    public static JsonElement VerifyToken(string token)
    {
        var parts = token.Split('.');
        Assert.Equal(Signature($"{parts[0]}.{parts[1]}", ApiSecret), parts[2]);
        return JsonSerializer.Deserialize<JsonElement>(Base64UrlEncoder.DecodeBytes(parts[1]));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.Equal("livekit.test:7880", request.RequestUri!.Authority);
        var grants = VerifyToken(request.Headers.Authorization!.Parameter!).GetProperty("video");
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);

        switch (request.RequestUri.AbsolutePath)
        {
            case "/twirp/livekit.RoomService/ListRooms":
                Assert.True(grants.GetProperty("roomList").GetBoolean());
                var rooms = Rooms.Keys.Select(name => new { sid = "RM_1", name, creation_time = "1765432100" }).ToList();
                if (OnListRooms is { } callback)
                {
                    await callback();
                }

                return Json(new { rooms });

            case "/twirp/livekit.RoomService/ListParticipants":
                var room = AdminRoom(grants, body);
                return Json(new
                {
                    participants = Rooms[room].Select((p, i) => new
                    {
                        sid = p.Sid,
                        identity = $"{p.UserId}",
                        state = "ACTIVE",
                        joined_at = $"{1765432100 + i}",
                        tracks = Screens.TryGetValue(p.Sid, out var track)
                            ? new[] { new { sid = track, type = "VIDEO", source = "SCREEN_SHARE" } }
                            : [],
                    }),
                });

            case "/twirp/livekit.RoomService/RemoveParticipant":
                Removed.Enqueue((AdminRoom(grants, body), body.GetProperty("identity").GetString()!));
                return Json(new { });

            default:
                return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    private static string AdminRoom(JsonElement grants, JsonElement body)
    {
        var room = body.GetProperty("room").GetString()!;
        Assert.True(grants.GetProperty("roomAdmin").GetBoolean());
        Assert.Equal(room, grants.GetProperty("room").GetString());
        return room;
    }

    private static HttpResponseMessage Json<T>(T value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private static string Sign(object claims, string secret)
    {
        var header = Encode(Encoding.UTF8.GetBytes("""{"alg":"HS256","typ":"JWT"}"""));
        var payload = Encode(JsonSerializer.SerializeToUtf8Bytes(claims));
        return $"{header}.{payload}.{Signature($"{header}.{payload}", secret)}";
    }

    private static string Signature(string data, string secret) =>
        Encode(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data)));

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
