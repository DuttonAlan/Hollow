using System.Net;
using System.Net.Http.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gateway;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Tests;

public sealed class GroupTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Creating_a_group_makes_the_caller_its_owner_and_tells_every_member()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var group = await alice.CreateGroupAsync("  Weekend  ", bob, bob, alice);

        Assert.Equal(ConversationKind.Group, group.Kind);
        Assert.Equal("Weekend", group.Name);
        Assert.Equal(alice.Id, group.OwnerId);
        Assert.Equal([alice.Id, bob.Id], group.Members.Select(m => m.Id).Order());
        var created = await bobSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationCreated);
        Assert.Equal(group.Id, created.Id);
        Assert.Equal(group.Id, Assert.Single(await bob.ListAsync()).Id);
    }

    [Fact]
    public async Task Creating_a_group_validates_name_and_members()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();

        foreach (var request in new CreateGroupRequest[]
        {
            new(" ", [bob.Id]),
            new(new string('x', 101), [bob.Id]),
            new("Group", null),
            new("Group", [alice.Id]),
            new("Group", [bob.Id, Guid.NewGuid()]),
            new("Group", [.. Enumerable.Range(0, 100).Select(_ => Guid.NewGuid())]),
        })
        {
            var response = await alice.Client.PostAsJsonAsync("/conversations/group", request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Only_the_owner_can_rename()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Before", bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.Forbidden, (await bob.RenameAsync(group.Id, "Nope")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eve.RenameAsync(group.Id, "Nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.RenameAsync(group.Id, " ")).StatusCode);

        var renamed = await TestApi.ReadAsync<ConversationDto>(alice.RenameAsync(group.Id, "After"));

        Assert.Equal("After", renamed.Name);
        Assert.Equal("After", (await bobSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).Name);
    }

    [Fact]
    public async Task Added_members_see_the_history_as_read()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Group", bob);
        await alice.SendAsync(group.Id, "before carol");
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var carolSocket = await factory.ConnectReadyAsync(carol);

        Assert.Equal(HttpStatusCode.Forbidden, (await bob.AddMembersAsync(group.Id, carol.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.AddMembersAsync(group.Id, Guid.NewGuid())).StatusCode);
        var updated = await TestApi.ReadAsync<ConversationDto>(alice.AddMembersAsync(group.Id, carol.Id, bob.Id));

        Assert.Equal(3, updated.Members.Count);
        var added = await bobSocket.ExpectAsync<MemberAddedData>(GatewayEvents.MemberAdded);
        Assert.Equal((group.Id, carol.Id), (added.ConversationId, added.Member.Id));
        await bobSocket.ExpectNothingAsync();
        var created = await carolSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationCreated);
        Assert.Equal(0, created.UnreadCount);
        Assert.Equal("before carol", Assert.Single((await carol.PageAsync(group.Id)).Messages).Content);

        await alice.SendAsync(group.Id, "hi carol");
        Assert.Equal(1, Assert.Single(await carol.ListAsync()).UnreadCount);
    }

    [Fact]
    public async Task Removed_members_lose_access_and_stay_listed_as_authors()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Group", bob, carol);
        var message = await bob.SendAsync(group.Id, "from bob");
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var carolSocket = await factory.ConnectReadyAsync(carol);

        Assert.Equal(HttpStatusCode.Forbidden, (await carol.RemoveMemberAsync(group.Id, bob.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.RemoveMemberAsync(group.Id, bob.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.RemoveMemberAsync(group.Id, bob.Id)).StatusCode);

        foreach (var socket in new[] { bobSocket, carolSocket })
        {
            var removed = await socket.ExpectAsync<MemberRemovedData>(GatewayEvents.MemberRemoved);
            Assert.Equal((group.Id, bob.Id), (removed.ConversationId, removed.UserId));
        }

        Assert.Empty(await bob.ListAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.EditAsync(message.Id, "changed")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync(message.Id)).StatusCode);
        Assert.Equal(bob.Id, Assert.Single((await carol.PageAsync(group.Id)).Authors).Id);

        await alice.SendAsync(group.Id, "without bob");
        await bobSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Ownership_passes_to_the_longest_standing_member_when_the_owner_leaves()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Group", carol);
        await alice.AddMembersAsync(group.Id, bob.Id);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.RemoveMemberAsync(group.Id, alice.Id)).StatusCode);

        await bobSocket.ExpectAsync(GatewayEvents.MemberRemoved);
        var updated = await bobSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated);
        Assert.Equal(carol.Id, updated.OwnerId);
        Assert.Equal(HttpStatusCode.OK, (await carol.RenameAsync(group.Id, "Carol's")).StatusCode);
    }

    [Fact]
    public async Task A_group_is_deleted_when_the_last_member_leaves()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Group", bob);
        await alice.SendAsync(group.Id, "hello");

        await bob.RemoveMemberAsync(group.Id, bob.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await alice.RemoveMemberAsync(group.Id, alice.Id)).StatusCode);

        Assert.False(await factory.WithDbAsync(db => db.Conversations.AnyAsync(c => c.Id == group.Id)));
        Assert.False(await factory.WithDbAsync(db => db.Messages.AnyAsync(m => m.ConversationId == group.Id)));
    }

    [Fact]
    public async Task Direct_conversations_cannot_be_changed()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var direct = await alice.OpenDirectAsync(bob);

        Assert.Null(direct.OwnerId);
        Assert.Equal(HttpStatusCode.Forbidden, (await alice.RenameAsync(direct.Id, "Name")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alice.AddMembersAsync(direct.Id, carol.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alice.RemoveMemberAsync(direct.Id, bob.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alice.RemoveMemberAsync(direct.Id, alice.Id)).StatusCode);
    }
}
