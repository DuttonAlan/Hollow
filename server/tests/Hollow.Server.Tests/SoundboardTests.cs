using System.Net;
using System.Text;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.LiveKit;
using Hollow.Server.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Hollow.Server.Tests;

public sealed class SoundboardTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Everyone_hears_about_a_new_sound_and_gets_only_its_samples()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var bobSocket = await factory.ConnectReadyAsync(bob);

        var sound = await alice.CreateSoundAsync("  Airhorn ", TestSounds.Wav(1.5), "📯");

        Assert.Equal(("Airhorn", "📯", 1500, (Guid?)alice.Id), (sound.Name, sound.Emoji, sound.DurationMs, sound.CreatedById));
        Assert.Equal(sound.Id, (await bobSocket.ExpectAsync<SoundDto>(GatewayEvents.SoundCreated)).Id);
        var response = await bob.Client.GetAsync(new Uri($"/sounds/{sound.Id}", UriKind.Relative));
        Assert.Equal("audio/wav", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(44 + 36_000 * 2, bytes.Length);
        Assert.Equal(1500, WaveAudio.Read(bytes)?.DurationMs);
        Assert.False(Encoding.ASCII.GetString(bytes).Contains(TestImages.Secret, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(5.5, 24_000, 1, 16, 1)]
    [InlineData(1, 24_000, 1, 8, 1)]
    [InlineData(1, 24_000, 1, 32, 3)]
    [InlineData(1, 96_000, 1, 16, 1)]
    [InlineData(1, 24_000, 6, 16, 1)]
    [InlineData(0, 24_000, 1, 16, 1)]
    public async Task Only_short_16_bit_pcm_is_accepted(double seconds, int sampleRate, int channels, int bits, int encoding)
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.TryCreateSoundAsync("Bad", TestSounds.Wav(seconds, sampleRate, channels, bits, encoding));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("This name is far too long for a sound", null)]
    [InlineData("Fine", "ab")]
    [InlineData("Fine", "👍👍")]
    public async Task Names_and_emoji_are_checked(string name, string? emoji)
    {
        using var alice = await factory.CreateUserAsync();

        var response = await alice.TryCreateSoundAsync(name, TestSounds.Wav(1), emoji);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Playing_a_sound_reaches_the_others_in_the_call_only()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Band", bob, carol);
        var sound = await alice.CreateSoundAsync("Drum", TestSounds.Wav(0.5));
        using var aliceSocket = await factory.ConnectReadyAsync(alice);
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var carolSocket = await factory.ConnectReadyAsync(carol);
        Join(group.Id, alice);
        Join(group.Id, bob);

        await aliceSocket.SendTextAsync(Play(group.Id, sound.Id));

        var played = await bobSocket.ExpectAsync<SoundPlayedData>(GatewayEvents.SoundPlayed);
        Assert.Equal((group.Id, sound.Id, alice.Id), (played.ConversationId, played.SoundId, played.UserId));
        await aliceSocket.ExpectNothingAsync();
        await carolSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Only_participants_can_play_existing_sounds_and_not_too_often()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        using var carol = await factory.CreateUserAsync();
        var group = await alice.CreateGroupAsync("Band", bob, carol);
        var sound = await alice.CreateSoundAsync("Drum", TestSounds.Wav(0.5));
        using var bobSocket = await factory.ConnectReadyAsync(bob);
        using var carolSocket = await factory.ConnectReadyAsync(carol);
        Join(group.Id, bob);

        // Carol isn't in the call, and there is no such sound.
        await carolSocket.SendTextAsync(Play(group.Id, sound.Id));
        await carolSocket.ExpectNothingAsync();
        Join(group.Id, carol);
        await carolSocket.SendTextAsync(Play(group.Id, Guid.NewGuid()));
        await carolSocket.ExpectNothingAsync();
        await bobSocket.ExpectNothingAsync();

        await carolSocket.SendTextAsync(Play(group.Id, sound.Id));
        await carolSocket.SendTextAsync(Play(group.Id, sound.Id));
        await carolSocket.ExpectNothingAsync();

        await bobSocket.ExpectAsync<SoundPlayedData>(GatewayEvents.SoundPlayed);
        await bobSocket.ExpectNothingAsync();
    }

    [Fact]
    public async Task Anyone_can_delete_a_sound_and_everyone_hears_about_it()
    {
        using var alice = await factory.CreateUserAsync();
        using var bob = await factory.CreateUserAsync();
        var sound = await alice.CreateSoundAsync("Gone", TestSounds.Wav(0.5));
        using var aliceSocket = await factory.ConnectReadyAsync(alice);

        var response = await bob.Client.DeleteAsync(new Uri($"/sounds/{sound.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(sound.Id, (await aliceSocket.ExpectAsync<DeletedData>(GatewayEvents.SoundDeleted)).Id);
        var audio = await alice.Client.GetAsync(new Uri($"/sounds/{sound.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, audio.StatusCode);
    }

    /// <summary>
    /// Straight into the registry, so no call events are sent.
    /// </summary>
    private void Join(Guid conversationId, TestUser user) =>
        factory.Services.GetRequiredService<CallRegistry>().Join(conversationId, new CallParticipant(user.Id, $"PA_{user.Id:N}"));

    private static string Play(Guid conversationId, Guid soundId) =>
        $$$"""{"type":"sound.play","data":{"conversationId":"{{{conversationId}}}","soundId":"{{{soundId}}}"}}""";
}
