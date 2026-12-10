using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Hollow.Server.Gateway;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class GatewayTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    private static readonly Uri WsUri = new("ws://localhost/ws");

    [Fact]
    public async Task Connect_sends_hello_and_registers_connection()
    {
        using var socket = await factory.Server.CreateWebSocketClient().ConnectAsync(WsUri, CancellationToken.None);

        var hello = await ReceiveAsync(socket);

        Assert.Equal(GatewayEvents.Hello, hello.Type);
        var data = hello.DataAs<HelloData>()!;
        Assert.NotEqual(Guid.Empty, data.ConnectionId);
        Assert.Equal(30_000, data.HeartbeatIntervalMs);

        var registry = factory.Services.GetRequiredService<ConnectionRegistry>();
        Assert.True(registry.ConnectionCount >= 1);
    }

    [Fact]
    public async Task Ping_is_answered_with_pong_echoing_data()
    {
        using var socket = await factory.Server.CreateWebSocketClient().ConnectAsync(WsUri, CancellationToken.None);
        await ReceiveAsync(socket); // hello

        await SendAsync(socket, """{"type":"ping","data":{"nonce":42}}""");
        var pong = await ReceiveAsync(socket);

        Assert.Equal(GatewayEvents.Pong, pong.Type);
        Assert.Equal(42, pong.Data!.Value.GetProperty("nonce").GetInt32());
    }

    [Theory]
    [InlineData("not json", "invalid_envelope")]
    [InlineData("""{"data":{}}""", "invalid_envelope")]
    [InlineData("""{"type":"nope"}""", "unknown_type")]
    public async Task Bad_frames_get_an_error_and_keep_the_connection_open(string frame, string expectedCode)
    {
        using var socket = await factory.Server.CreateWebSocketClient().ConnectAsync(WsUri, CancellationToken.None);
        await ReceiveAsync(socket); // hello

        await SendAsync(socket, frame);
        var error = await ReceiveAsync(socket);

        Assert.Equal(GatewayEvents.Error, error.Type);
        Assert.Equal(expectedCode, error.DataAs<ErrorData>()!.Code);
        Assert.Equal(WebSocketState.Open, socket.State);
    }

    private static Task SendAsync(WebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

    private static async Task<GatewayEnvelope> ReceiveAsync(WebSocket socket)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var buffer = new byte[16 * 1024];
        var result = await socket.ReceiveAsync(buffer, cts.Token);
        Assert.True(result.EndOfMessage);
        return JsonSerializer.Deserialize<GatewayEnvelope>(buffer.AsSpan(0, result.Count), GatewayEnvelope.JsonOptions)!;
    }
}
