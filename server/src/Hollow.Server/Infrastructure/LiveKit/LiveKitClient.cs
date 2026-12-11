using System.Net;
using System.Net.Http.Headers;

namespace Hollow.Server.Infrastructure.LiveKit;

/// <summary>
/// The calls this server makes to LiveKit's room service.
/// </summary>
public sealed class LiveKitClient(HttpClient http, LiveKitTokens tokens)
{
    public async Task<IReadOnlyList<LiveKitRoom>> ListRoomsAsync(CancellationToken ct)
    {
        using var response = await PostAsync("ListRooms", new { }, tokens.CreateApiToken(), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoomList>(LiveKitJson.Api, ct))?.Rooms ?? [];
    }

    /// <summary>
    /// Empty if the room doesn't exist.
    /// </summary>
    public async Task<IReadOnlyList<LiveKitParticipant>> ListParticipantsAsync(string room, CancellationToken ct)
    {
        using var response = await PostAsync("ListParticipants", new { room }, tokens.CreateApiToken(room), ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ParticipantList>(LiveKitJson.Api, ct))?.Participants ?? [];
    }

    /// <summary>
    /// Disconnects the participant. Does nothing if they aren't in the room.
    /// </summary>
    public async Task RemoveParticipantAsync(string room, string identity, CancellationToken ct)
    {
        using var response = await PostAsync("RemoveParticipant", new { room, identity }, tokens.CreateApiToken(room), ct);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    private async Task<HttpResponseMessage> PostAsync<T>(string method, T body, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"twirp/livekit.RoomService/{method}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(body);
        return await http.SendAsync(request, ct);
    }

    private sealed record RoomList(IReadOnlyList<LiveKitRoom>? Rooms);

    private sealed record ParticipantList(IReadOnlyList<LiveKitParticipant>? Participants);
}
