using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Hollow.Server.Conversations;
using Hollow.Server.Gateway;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class GatewayTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Connections_without_a_valid_token_are_refused()
    {
        var client = factory.Server.CreateWebSocketClient();

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            client.ConnectAsync(new Uri("ws://localhost/ws"), CancellationToken.None));
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            client.ConnectAsync(new Uri("ws://localhost/ws?access_token=nope"), CancellationToken.None));
    }

    [Fact]
    public async Task Connect_sends_hello_then_ready_with_user_and_conversations()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await OpenAsync(alice, bob);

        using var socket = await ConnectAsync(alice);

        var hello = await ReceiveAsync(socket);
        Assert.Equal(GatewayEvents.Hello, hello.Type);
        Assert.Equal(30_000, hello.DataAs<HelloData>()!.HeartbeatIntervalMs);

        var ready = await ReceiveAsync(socket);
        Assert.Equal(GatewayEvents.Ready, ready.Type);
        var data = ready.DataAs<ReadyData>()!;
        Assert.Equal(alice.Id, data.User.Id);
        Assert.Equal(conversation.Id, Assert.Single(data.Conversations).Id);
        Assert.True(factory.Services.GetRequiredService<ConnectionRegistry>().IsOnline(alice.Id));
    }

    [Fact]
    public async Task Ping_is_answered_with_pong_echoing_data()
    {
        using var alice = await factory.CreateUserAsync();
        using var socket = await ConnectReadyAsync(alice);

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
        using var alice = await factory.CreateUserAsync();
        using var socket = await ConnectReadyAsync(alice);

        await SendAsync(socket, frame);
        var error = await ReceiveAsync(socket);

        Assert.Equal(GatewayEvents.Error, error.Type);
        Assert.Equal(expectedCode, error.DataAs<ErrorData>()!.Code);
        Assert.Equal(WebSocketState.Open, socket.State);
    }

    [Fact]
    public async Task New_conversations_and_messages_are_pushed_to_members_only()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        using var bobSocket = await ConnectReadyAsync(bob);
        using var eveSocket = await ConnectReadyAsync(eve);

        var conversation = await OpenAsync(alice, bob);
        var created = await ReceiveAsync(bobSocket);
        Assert.Equal(GatewayEvents.ConversationCreated, created.Type);
        Assert.Equal(conversation.Id, created.DataAs<ConversationDto>()!.Id);

        await alice.Client.PostAsJsonAsync($"/conversations/{conversation.Id}/messages", new SendMessageRequest("hello bob", "n-1"));
        var message = await ReceiveAsync(bobSocket);
        Assert.Equal(GatewayEvents.MessageCreated, message.Type);
        var data = message.DataAs<MessageDto>()!;
        Assert.Equal("hello bob", data.Content);
        Assert.Equal("n-1", data.Nonce);
        Assert.Equal(alice.Id, data.AuthorId);

        // Eve got nothing: her next frame is the answer to her own ping.
        await SendAsync(eveSocket, """{"type":"ping"}""");
        Assert.Equal(GatewayEvents.Pong, (await ReceiveAsync(eveSocket)).Type);
    }

    private static async Task<ConversationDto> OpenAsync(TestUser from, TestUser to)
    {
        var response = await from.Client.PostAsJsonAsync("/conversations/direct", new CreateDirectRequest(to.Id));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ConversationDto>(TestJson.Options))!;
    }

    private Task<WebSocket> ConnectAsync(TestUser user) =>
        factory.Server.CreateWebSocketClient().ConnectAsync(
            new Uri($"ws://localhost/ws?access_token={user.Auth.AccessToken}"), CancellationToken.None);

    private async Task<WebSocket> ConnectReadyAsync(TestUser user)
    {
        var socket = await ConnectAsync(user);
        Assert.Equal(GatewayEvents.Hello, (await ReceiveAsync(socket)).Type);
        Assert.Equal(GatewayEvents.Ready, (await ReceiveAsync(socket)).Type);
        return socket;
    }

    private static Task SendAsync(WebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

    private static async Task<GatewayEnvelope> ReceiveAsync(WebSocket socket)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var buffer = new byte[64 * 1024];
        var result = await socket.ReceiveAsync(buffer, cts.Token);
        Assert.True(result.EndOfMessage);
        return JsonSerializer.Deserialize<GatewayEnvelope>(buffer.AsSpan(0, result.Count), GatewayEnvelope.JsonOptions)!;
    }
}
