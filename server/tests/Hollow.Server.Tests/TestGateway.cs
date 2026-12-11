using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Hollow.Server.Infrastructure.Gateway;
using Microsoft.AspNetCore.TestHost;

namespace Hollow.Server.Tests;

public static class TestGateway
{
    public static Task<WebSocket> ConnectAsync(this HollowFactory factory, TestUser user) =>
        factory.Server.CreateWebSocketClient().ConnectAsync(
            new Uri($"ws://localhost/ws?access_token={user.Auth.AccessToken}"), CancellationToken.None);

    /// <summary>
    /// Connects and consumes <c>hello</c> and <c>ready</c>.
    /// </summary>
    public static async Task<WebSocket> ConnectReadyAsync(this HollowFactory factory, TestUser user)
    {
        var socket = await factory.ConnectAsync(user);
        await socket.ExpectAsync(GatewayEvents.Hello);
        await socket.ExpectAsync(GatewayEvents.Ready);
        return socket;
    }

    public static Task SendTextAsync(this WebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

    /// <summary>
    /// The next event. Skips who comes online and goes offline, as that includes the users of other tests.
    /// </summary>
    public static async Task<GatewayEnvelope> ReceiveAsync(this WebSocket socket)
    {
        while (true)
        {
            var envelope = await socket.ReceiveAnyAsync();
            if (envelope.Type != GatewayEvents.PresenceUpdated)
            {
                return envelope;
            }
        }
    }

    /// <summary>
    /// The next change of the user's presence, skipping all other events.
    /// </summary>
    public static async Task<bool> ReceivePresenceAsync(this WebSocket socket, TestUser user)
    {
        while (true)
        {
            var envelope = await socket.ReceiveAnyAsync();
            if (envelope.Type == GatewayEvents.PresenceUpdated
                && envelope.DataAs<PresenceData>() is { } presence && presence.UserId == user.Id)
            {
                return presence.IsOnline;
            }
        }
    }

    /// <summary>
    /// Checks that no change of the user's presence is waiting.
    /// </summary>
    public static async Task ExpectNoPresenceAsync(this WebSocket socket, TestUser user)
    {
        await socket.SendTextAsync("""{"type":"ping"}""");
        GatewayEnvelope envelope;
        while ((envelope = await socket.ReceiveAnyAsync()).Type != GatewayEvents.Pong)
        {
            Assert.NotEqual(user.Id, envelope.DataAs<PresenceData>()?.UserId);
        }
    }

    public static Task CloseAsync(this WebSocket socket) =>
        socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);

    private static async Task<GatewayEnvelope> ReceiveAnyAsync(this WebSocket socket)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var buffer = new byte[64 * 1024];
        var result = await socket.ReceiveAsync(buffer, cts.Token);
        Assert.True(result.EndOfMessage);
        return JsonSerializer.Deserialize<GatewayEnvelope>(buffer.AsSpan(0, result.Count), GatewayEnvelope.JsonOptions)!;
    }

    public static async Task<GatewayEnvelope> ExpectAsync(this WebSocket socket, string type)
    {
        var envelope = await socket.ReceiveAsync();
        Assert.Equal(type, envelope.Type);
        return envelope;
    }

    public static async Task<T> ExpectAsync<T>(this WebSocket socket, string type) =>
        (await socket.ExpectAsync(type)).DataAs<T>()!;

    /// <summary>
    /// Checks that no event is waiting: the next frame is the answer to this ping.
    /// </summary>
    public static async Task ExpectNothingAsync(this WebSocket socket)
    {
        await socket.SendTextAsync("""{"type":"ping"}""");
        await socket.ExpectAsync(GatewayEvents.Pong);
    }
}
