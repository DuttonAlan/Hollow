using System.Net;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.LiveKit;
using Hollow.Server.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class CallTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Members_get_a_token_for_the_conversations_room()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        var dto = await TestApi.ReadAsync<CallTokenDto>(alice.TryGetCallTokenAsync(conversation.Id));

        Assert.Equal(FakeLiveKit.Url, dto.Url);
        var claims = FakeLiveKit.VerifyToken(dto.Token);
        Assert.Equal(FakeLiveKit.ApiKey, claims.GetProperty("iss").GetString());
        Assert.Equal($"{alice.Id}", claims.GetProperty("sub").GetString());
        Assert.Equal(alice.Auth.User.DisplayName, claims.GetProperty("name").GetString());
        Assert.InRange(claims.GetProperty("exp").GetInt64() - DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 60, 180);
        var video = claims.GetProperty("video");
        Assert.Equal($"{conversation.Id}", video.GetProperty("room").GetString());
        Assert.True(video.GetProperty("roomJoin").GetBoolean());
        Assert.Equal(
            ["microphone", "screen_share", "screen_share_audio"],
            video.GetProperty("canPublishSources").EnumerateArray().Select(s => s.GetString()));
        Assert.False(video.TryGetProperty("roomAdmin", out _));
    }

    [Fact]
    public async Task Others_get_no_token()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);

        Assert.Equal(HttpStatusCode.NotFound, (await eve.TryGetCallTokenAsync(conversation.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.TryGetCallTokenAsync(Guid.NewGuid())).StatusCode);
        using var anonymous = factory.CreateClient();
        var response = await anonymous.PostAsync(new Uri($"/conversations/{conversation.Id}/call/token", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Webhooks_without_a_valid_signature_are_refused()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var body = FakeLiveKit.Participant(LiveKitWebhook.ParticipantJoined, conversation.Id, alice.Id, "PA_1");
        var joinToken = (await TestApi.ReadAsync<CallTokenDto>(alice.TryGetCallTokenAsync(conversation.Id))).Token;

        string[] tokens =
        [
            "",
            "nope",
            FakeLiveKit.SignWebhook(body, secret: "other"),
            FakeLiveKit.SignWebhook(body, expiresInSeconds: -60),
            FakeLiveKit.SignWebhook(body + " "),
            joinToken, // signed with the same secret, but every member can get one
        ];
        using var client = factory.CreateClient();
        foreach (var token in tokens)
        {
            using var request = FakeLiveKit.Webhook(body, token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
        }

        Assert.Null(Calls.Find(conversation.Id));
    }

    [Fact]
    public async Task Members_hear_about_a_call_from_start_to_end()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var socket = await factory.ConnectReadyAsync(bob);
        using var eveSocket = await factory.ConnectReadyAsync(eve);

        await JoinAsync(conversation.Id, alice, "PA_a");
        var started = await socket.ExpectAsync<CallDto>(GatewayEvents.CallStarted);
        Assert.Equal(conversation.Id, started.ConversationId);
        Assert.Equal(alice.Id, started.StartedBy);
        Assert.Equal([alice.Id], started.ParticipantIds);

        await JoinAsync(conversation.Id, bob, "PA_b");
        var joined = await socket.ExpectAsync<CallParticipantData>(GatewayEvents.CallParticipantJoined);
        Assert.Equal(bob.Id, joined.UserId);
        Assert.Equal(started.Id, joined.Call.Id);
        Assert.Equal([alice.Id, bob.Id], joined.Call.ParticipantIds);

        await LeaveAsync(conversation.Id, alice, "PA_a");
        var left = await socket.ExpectAsync<CallParticipantData>(GatewayEvents.CallParticipantLeft);
        Assert.Equal(alice.Id, left.UserId);
        Assert.Equal([bob.Id], left.Call.ParticipantIds);

        await LeaveAsync(conversation.Id, bob, "PA_b");
        var ended = await socket.ExpectAsync<CallEndedData>(GatewayEvents.CallEnded);
        Assert.Equal(new CallEndedData(started.Id, conversation.Id), ended);

        // LiveKit closes the empty room later.
        await SendAsync(FakeLiveKit.Participant(LiveKitWebhook.RoomFinished, conversation.Id, bob.Id, "PA_b"));
        await socket.ExpectNothingAsync();
        await eveSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Repeated_webhooks_and_replaced_connections_change_nothing()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var socket = await factory.ConnectReadyAsync(bob);

        await JoinAsync(conversation.Id, alice, "PA_old");
        await socket.ExpectAsync(GatewayEvents.CallStarted);

        await JoinAsync(conversation.Id, alice, "PA_old");
        await JoinAsync(conversation.Id, alice, "PA_new");
        await LeaveAsync(conversation.Id, alice, "PA_old");
        await socket.ExpectNothingAsync();

        await LeaveAsync(conversation.Id, alice, "PA_new");
        await socket.ExpectAsync(GatewayEvents.CallEnded);
    }

    [Fact]
    public async Task Rooms_that_belong_to_no_conversation_are_ignored()
    {
        await SendAsync("""{"event":"participant_joined","room":{"name":"test"},"participant":{"sid":"PA_1","identity":"user-1"}}""");
        await SendAsync("""{"event":"track_published","room":{"name":"test"}}""");
    }

    [Fact]
    public async Task Ready_lists_running_calls()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var withCall = await alice.OpenDirectAsync(bob);
        await alice.OpenDirectAsync(carol);
        await JoinAsync(withCall.Id, bob, "PA_b");

        using var socket = await factory.ConnectAsync(alice);
        await socket.ExpectAsync(GatewayEvents.Hello);
        var ready = await socket.ExpectAsync<ReadyData>(GatewayEvents.Ready);
        Assert.Equal(withCall.Id, Assert.Single(ready.Calls).ConversationId);

        using var carolSocket = await factory.ConnectAsync(carol);
        await carolSocket.ExpectAsync(GatewayEvents.Hello);
        Assert.Empty((await carolSocket.ExpectAsync<ReadyData>(GatewayEvents.Ready)).Calls);
    }

    [Fact]
    public async Task Added_members_hear_about_the_running_call()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Group", bob);
        await JoinAsync(group.Id, alice, "PA_a");
        using var socket = await factory.ConnectReadyAsync(carol);

        await alice.AddMembersAsync(group.Id, carol.Id);

        await socket.ExpectAsync(GatewayEvents.ConversationCreated);
        Assert.Equal(group.Id, (await socket.ExpectAsync<CallDto>(GatewayEvents.CallStarted)).ConversationId);
    }

    [Fact]
    public async Task Removed_members_are_disconnected_from_the_call()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Group", bob, carol);
        await JoinAsync(group.Id, alice, "PA_a");
        await JoinAsync(group.Id, bob, "PA_b");

        await alice.RemoveMemberAsync(group.Id, bob.Id);
        Assert.Contains(($"{group.Id}", $"{bob.Id}"), factory.LiveKit.Removed);

        // Carol wasn't in the call yet, but still holds a token from before.
        await alice.RemoveMemberAsync(group.Id, carol.Id);
        Assert.DoesNotContain(($"{group.Id}", $"{carol.Id}"), factory.LiveKit.Removed);
        await JoinAsync(group.Id, carol, "PA_c");
        Assert.Contains(($"{group.Id}", $"{carol.Id}"), factory.LiveKit.Removed);
        Assert.DoesNotContain(carol.Id, Calls.Find(group.Id)!.ParticipantIds);
    }

    [Fact]
    public async Task Sync_takes_over_what_LiveKit_reports()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var socket = await factory.ConnectReadyAsync(alice);
        var room = $"{conversation.Id}";

        factory.LiveKit.Rooms[room] = [(alice.Id, "PA_a"), (bob.Id, "PA_b"), (eve.Id, "PA_e")];
        await SyncAsync();
        var call = await socket.ExpectAsync<CallDto>(GatewayEvents.CallStarted);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765432100), call.StartedAt);
        await socket.ExpectAsync(GatewayEvents.CallParticipantJoined);
        Assert.Equal([alice.Id, bob.Id], Calls.Find(conversation.Id)!.ParticipantIds);
        Assert.Contains((room, $"{eve.Id}"), factory.LiveKit.Removed);

        await SyncAsync();
        await socket.ExpectNothingAsync();

        factory.LiveKit.Rooms[room] = [(bob.Id, "PA_b")];
        await SyncAsync();
        Assert.Equal(alice.Id, (await socket.ExpectAsync<CallParticipantData>(GatewayEvents.CallParticipantLeft)).UserId);

        factory.LiveKit.Rooms.TryRemove(room, out _);
        await SyncAsync();
        await socket.ExpectAsync(GatewayEvents.CallEnded);
    }

    [Fact]
    public async Task Sync_does_not_undo_a_webhook_that_arrived_meanwhile()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        factory.LiveKit.OnListRooms = () => JoinAsync(conversation.Id, alice, "PA_a");

        try
        {
            await SyncAsync();
        }
        finally
        {
            factory.LiveKit.OnListRooms = null;
        }

        Assert.NotNull(Calls.Find(conversation.Id));
    }

    [Fact]
    public async Task Members_hear_who_shares_a_screen()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.CreateGroupAsync("Group", bob);
        await JoinAsync(conversation.Id, alice, "PA_a");
        await JoinAsync(conversation.Id, bob, "PA_b");
        using var socket = await factory.ConnectReadyAsync(bob);

        await ShareAsync(LiveKitWebhook.TrackPublished, conversation.Id, alice, "PA_a", "TR_1");
        Assert.Equal([alice.Id], (await socket.ExpectAsync<CallDto>(GatewayEvents.CallUpdated)).ScreenSharerIds);

        // A repeated webhook, the screen's audio, and a connection that isn't in the call change nothing.
        await ShareAsync(LiveKitWebhook.TrackPublished, conversation.Id, alice, "PA_a", "TR_1");
        await ShareAsync(LiveKitWebhook.TrackPublished, conversation.Id, bob, "PA_b", "TR_2", "SCREEN_SHARE_AUDIO");
        await ShareAsync(LiveKitWebhook.TrackPublished, conversation.Id, bob, "PA_old", "TR_3");
        await socket.ExpectNothingAsync();

        await ShareAsync(LiveKitWebhook.TrackPublished, conversation.Id, bob, "PA_b", "TR_4");
        Assert.Equal([alice.Id, bob.Id], (await socket.ExpectAsync<CallDto>(GatewayEvents.CallUpdated)).ScreenSharerIds);

        await ShareAsync(LiveKitWebhook.TrackUnpublished, conversation.Id, alice, "PA_a", "TR_1");
        Assert.Equal([bob.Id], (await socket.ExpectAsync<CallDto>(GatewayEvents.CallUpdated)).ScreenSharerIds);

        // Leaving ends the share; a new connection of the same user starts without one.
        await LeaveAsync(conversation.Id, bob, "PA_b");
        Assert.Empty((await socket.ExpectAsync<CallParticipantData>(GatewayEvents.CallParticipantLeft)).Call.ScreenSharerIds);
        await ShareAsync(LiveKitWebhook.TrackPublished, conversation.Id, alice, "PA_a", "TR_5");
        await socket.ExpectAsync(GatewayEvents.CallUpdated);
        await JoinAsync(conversation.Id, alice, "PA_a2");
        Assert.Empty((await socket.ExpectAsync<CallDto>(GatewayEvents.CallUpdated)).ScreenSharerIds);
    }

    [Fact]
    public async Task Sync_takes_over_who_shares_a_screen()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        var room = $"{conversation.Id}";
        factory.LiveKit.Rooms[room] = [(alice.Id, "PA_sa"), (bob.Id, "PA_sb")];
        await SyncAsync();
        using var socket = await factory.ConnectReadyAsync(bob);

        try
        {
            factory.LiveKit.Screens["PA_sa"] = "TR_sa";
            await SyncAsync();
            Assert.Equal([alice.Id], (await socket.ExpectAsync<CallDto>(GatewayEvents.CallUpdated)).ScreenSharerIds);

            await SyncAsync();
            await socket.ExpectNothingAsync();

            factory.LiveKit.Screens.TryRemove("PA_sa", out _);
            await SyncAsync();
            Assert.Empty((await socket.ExpectAsync<CallDto>(GatewayEvents.CallUpdated)).ScreenSharerIds);
        }
        finally
        {
            factory.LiveKit.Rooms.TryRemove(room, out _);
            await SyncAsync();
        }
    }

    private Task ShareAsync(
        string type, Guid conversationId, TestUser user, string sid, string trackSid, string source = "SCREEN_SHARE") =>
        SendAsync(FakeLiveKit.Track(type, conversationId, user.Id, sid, trackSid, source));

    private CallRegistry Calls => factory.Services.GetRequiredService<CallRegistry>();

    private Task JoinAsync(Guid conversationId, TestUser user, string sid) =>
        SendAsync(FakeLiveKit.Participant(LiveKitWebhook.ParticipantJoined, conversationId, user.Id, sid));

    private Task LeaveAsync(Guid conversationId, TestUser user, string sid) =>
        SendAsync(FakeLiveKit.Participant(LiveKitWebhook.ParticipantLeft, conversationId, user.Id, sid));

    private async Task SendAsync(string body)
    {
        using var client = factory.CreateClient();
        using var request = FakeLiveKit.Webhook(body);
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
    }

    private async Task SyncAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CallService>().SyncAsync(CancellationToken.None);
    }
}
