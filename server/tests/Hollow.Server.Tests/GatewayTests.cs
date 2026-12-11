using System.Net.Http.Json;
using System.Net.WebSockets;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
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
        var conversation = await alice.OpenDirectAsync(bob);

        using var socket = await factory.ConnectAsync(alice);

        var hello = await socket.ReceiveAsync();
        Assert.Equal(GatewayEvents.Hello, hello.Type);
        Assert.Equal(30_000, hello.DataAs<HelloData>()!.HeartbeatIntervalMs);

        var ready = await socket.ReceiveAsync();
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
        using var socket = await factory.ConnectReadyAsync(alice);

        await socket.SendTextAsync("""{"type":"ping","data":{"nonce":42}}""");
        var pong = await socket.ReceiveAsync();

        Assert.Equal(GatewayEvents.Pong, pong.Type);
        Assert.Equal(42, pong.Data!.Value.GetProperty("nonce").GetInt32());
    }

    [Theory]
    [InlineData("not json", "invalid_envelope")]
    [InlineData("""{"data":{}}""", "invalid_envelope")]
    [InlineData("""{"type":"nope"}""", "unknown_type")]
    [InlineData("""{"type":"typing.start"}""", "invalid_data")]
    [InlineData("""{"type":"typing.start","data":{"conversationId":"nope"}}""", "invalid_data")]
    public async Task Bad_frames_get_an_error_and_keep_the_connection_open(string frame, string expectedCode)
    {
        using var alice = await factory.CreateUserAsync();
        using var socket = await factory.ConnectReadyAsync(alice);

        await socket.SendTextAsync(frame);
        var error = await socket.ReceiveAsync();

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
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var eveSocket = await factory.ConnectReadyAsync(eve);

        var conversation = await alice.OpenDirectAsync(bob);
        var created = await bobSocket.ReceiveAsync();
        Assert.Equal(GatewayEvents.ConversationCreated, created.Type);
        Assert.Equal(conversation.Id, created.DataAs<ConversationDto>()!.Id);

        await alice.Client.PostAsJsonAsync($"/conversations/{conversation.Id}/messages", new SendMessageRequest("hello bob", "n-1"));
        var message = await bobSocket.ReceiveAsync();
        Assert.Equal(GatewayEvents.MessageCreated, message.Type);
        var data = message.DataAs<MessageDto>()!;
        Assert.Equal("hello bob", data.Content);
        Assert.Equal("n-1", data.Nonce);
        Assert.Equal(alice.Id, data.AuthorId);

        // Eve got nothing: her next frame is the answer to her own ping.
        await eveSocket.SendTextAsync("""{"type":"ping"}""");
        Assert.Equal(GatewayEvents.Pong, (await eveSocket.ReceiveAsync()).Type);
    }
}
