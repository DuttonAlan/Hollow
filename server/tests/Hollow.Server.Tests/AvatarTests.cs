using System.Net;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.Storage;
using SkiaSharp;

namespace Hollow.Server.Tests;

public sealed class AvatarTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Everyone_can_see_a_profile_picture()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var me = await TestApi.ReadAsync<CurrentUserDto>(alice.TrySetAvatarAsync(TestImages.Png(300, 200)));

        var avatarId = Assert.NotNull(me.AvatarId);
        Assert.Equal(avatarId, (await bobSocket.ExpectAsync<UserDto>(GatewayEvents.UserUpdated)).AvatarId);
        var response = await bob.Client.GetAsync(new Uri($"/avatars/{avatarId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("immutable", response.Headers.CacheControl?.Extensions.Select(e => e.Name) ?? []);
        using var picture = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync());
        // The largest square in the middle, half red and half blue.
        Assert.Equal((200, 200), (picture.Width, picture.Height));
        Assert.True(picture.GetPixel(10, 100).Red > 200);
        Assert.True(picture.GetPixel(190, 100).Blue > 200);

        using var anonymous = factory.CreateClient();
        var unauthorized = await anonymous.GetAsync(new Uri($"/avatars/{avatarId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    [Fact]
    public async Task Pictures_are_cut_where_the_user_chose_and_made_small()
    {
        using var alice = await factory.CreateUserAsync();

        var me = await TestApi.ReadAsync<CurrentUserDto>(alice.TrySetAvatarAsync(TestImages.Png(1200, 600), crop: (700, 0, 500)));

        var bytes = await alice.Client.GetByteArrayAsync(new Uri($"/avatars/{me.AvatarId}", UriKind.Relative));
        using var picture = SKBitmap.Decode(bytes);
        Assert.Equal((AvatarImage.Edge, AvatarImage.Edge), (picture.Width, picture.Height));
        Assert.True(picture.GetPixel(10, 10).Blue > 200);
        Assert.False(Encoding.ASCII.GetString(bytes).Contains(TestImages.Secret, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null, null, null, 0, 50, 100)]
    [InlineData(-10, -10, 50, 0, 0, 50)]
    [InlineData(90, 190, 50, 50, 150, 50)]
    [InlineData(0, 0, 500, 0, 0, 100)]
    public void Squares_are_moved_and_shrunk_into_the_picture(int? x, int? y, int? size, int fitX, int fitY, int fitSize)
    {
        CropSquare? crop = size is { } s ? new CropSquare(x!.Value, y!.Value, s) : null;

        Assert.Equal(new CropSquare(fitX, fitY, fitSize), AvatarImage.Fit(crop, width: 100, height: 200));
    }

    [Fact]
    public void Crops_are_in_the_turned_pictures_pixels()
    {
        // Stored 200×100 and turned a quarter clockwise: shown 100×200 with red on top.
        using var image = new MemoryStream(TestImages.Jpeg(200, 100, orientation: 6));

        var webp = AvatarImage.Create(image, new CropSquare(0, 0, 100));

        using var picture = SKBitmap.Decode(webp);
        Assert.Equal((100, 100), (picture.Width, picture.Height));
        Assert.True(picture.GetPixel(50, 10).Red > 200);
        Assert.True(picture.GetPixel(50, 90).Red > 200);
    }

    [Fact]
    public async Task A_new_picture_replaces_the_old_one()
    {
        using var alice = await factory.CreateUserAsync();
        var first = await TestApi.ReadAsync<CurrentUserDto>(alice.TrySetAvatarAsync(TestImages.Png(64, 64)));

        var second = await TestApi.ReadAsync<CurrentUserDto>(alice.TrySetAvatarAsync(TestImages.Jpeg(64, 64)));

        Assert.NotEqual(first.AvatarId, second.AvatarId);
        var old = await alice.Client.GetAsync(new Uri($"/avatars/{first.AvatarId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);

        var removed = await TestApi.ReadAsync<CurrentUserDto>(alice.Client.DeleteAsync(new Uri("/users/me/avatar", UriKind.Relative)));
        Assert.Null(removed.AvatarId);
        Assert.DoesNotContain(factory.StoredFiles(), f => f.Contains($"{second.AvatarId:N}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_images_are_taken()
    {
        using var alice = await factory.CreateUserAsync();

        var text = await alice.TrySetAvatarAsync("not a picture"u8.ToArray());
        var badCrop = await alice.TrySetAvatarAsync(TestImages.Png(64, 64), crop: (0, 0, 0));
        var tooLarge = await alice.TrySetAvatarAsync(new byte[HollowFactory.MaxFileBytes + 1]);

        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badCrop.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
    }

    [Fact]
    public async Task Only_the_owner_changes_a_groups_picture()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var eve = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Pictures", bob);
        var direct = await alice.OpenDirectAsync(bob);
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var updated = await TestApi.ReadAsync<ConversationDto>(alice.TrySetAvatarAsync(TestImages.Png(64, 64), groupId: group.Id));

        Assert.NotNull(updated.AvatarId);
        Assert.Equal(updated.AvatarId, (await bobSocket.ExpectAsync<ConversationDto>(GatewayEvents.ConversationUpdated)).AvatarId);
        Assert.Equal(HttpStatusCode.Forbidden, (await bob.TrySetAvatarAsync(TestImages.Png(64, 64), groupId: group.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eve.TrySetAvatarAsync(TestImages.Png(64, 64), groupId: group.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await alice.TrySetAvatarAsync(TestImages.Png(64, 64), groupId: direct.Id)).StatusCode);

        // The group's picture goes with the group when the last member leaves.
        await alice.RemoveMemberAsync(group.Id, bob.Id);
        await alice.RemoveMemberAsync(group.Id, alice.Id);
        Assert.DoesNotContain(factory.StoredFiles(), f => f.Contains($"{updated.AvatarId:N}", StringComparison.Ordinal));
    }
}
