using Hollow.Server.Infrastructure.Gateway;

namespace Hollow.Server.Tests;

public sealed class TypingTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Typing_is_passed_on_to_the_other_members_only()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var eveSocket = await factory.ConnectReadyAsync(eve);

        await aliceSocket.SendTextAsync(TypingStart(conversation.Id));

        var typing = await bobSocket.ExpectAsync<TypingData>(GatewayEvents.TypingStarted);
        Assert.Equal((conversation.Id, alice.Id), (typing.ConversationId, typing.UserId));
        await aliceSocket.ExpectNothingAsync();
        await eveSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Repeated_signals_are_passed_on_once_per_interval()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        var frame = TypingStart(conversation.Id);

        await aliceSocket.SendTextAsync(frame);
        await aliceSocket.SendTextAsync(frame);
        // Frames are handled in order, so both are handled once the answer to this ping arrives.
        await aliceSocket.ExpectNothingAsync();

        await bobSocket.ExpectAsync<TypingData>(GatewayEvents.TypingStarted);
        await bobSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Signals_for_conversations_of_others_are_ignored()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var conversation = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var eveSocket = await factory.ConnectReadyAsync(eve);

        await eveSocket.SendTextAsync(TypingStart(conversation.Id));
        await eveSocket.ExpectNothingAsync();

        await bobSocket.ExpectNothingAsync();
    }

    private static string TypingStart(Guid conversationId) =>
        $$$"""{"type":"typing.start","data":{"conversationId":"{{{conversationId}}}"}}""";
}
