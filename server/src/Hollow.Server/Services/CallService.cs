using System.Text.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.Gateway;
using Hollow.Server.Infrastructure.LiveKit;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Services;

/// <summary>
/// Voice calls. Each conversation has one LiveKit room, named after its ID, and participants are identified by their
/// user ID. Who is in a call comes from LiveKit, through webhooks and a regular comparison with its rooms.
/// </summary>
public sealed partial class CallService(
    HollowDbContext db,
    ConnectionRegistry gateway,
    CallRegistry calls,
    LiveKitClient liveKit,
    LiveKitTokens tokens,
    IOptions<LiveKitOptions> options,
    ILogger<CallService> logger)
{
    public async Task<CallTokenDto> CreateTokenAsync(Guid conversationId, Guid userId, CancellationToken ct)
    {
        var displayName = await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId && m.UserId == userId)
            .Select(m => m.User.DisplayName)
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();

        return new CallTokenDto(options.Value.Url, tokens.CreateJoinToken($"{conversationId}", $"{userId}", displayName));
    }

    /// <summary>
    /// Applies a webhook from LiveKit. Rooms and participants that aren't named after IDs don't belong to a
    /// conversation and are ignored.
    /// </summary>
    public async Task HandleWebhookAsync(string? token, ReadOnlyMemory<byte> body, CancellationToken ct)
    {
        if (!await tokens.IsWebhookAuthenticAsync(token, body))
        {
            throw new UnauthorizedException("The webhook's signature is invalid.");
        }

        var webhook = JsonSerializer.Deserialize<LiveKitWebhook>(body.Span, LiveKitJson.Webhook);
        if (!Guid.TryParse(webhook?.Room?.Name, out var conversationId))
        {
            return;
        }

        if (webhook.Event == LiveKitWebhook.RoomFinished)
        {
            await PublishAsync(calls.End(conversationId));
        }
        else if (ToParticipant(webhook.Participant) is { } participant)
        {
            if (webhook.Event == LiveKitWebhook.ParticipantLeft)
            {
                await PublishAsync(calls.Leave(conversationId, participant));
            }
            else if (webhook.Event is LiveKitWebhook.TrackPublished or LiveKitWebhook.TrackUnpublished)
            {
                if (webhook.Track is { IsScreenShare: true, Sid: { } trackSid })
                {
                    var screen = new ScreenShare(participant, trackSid);
                    await PublishAsync(webhook.Event == LiveKitWebhook.TrackPublished
                        ? calls.StartScreen(conversationId, screen)
                        : calls.StopScreen(conversationId, screen));
                }
            }
            else if (webhook.Event == LiveKitWebhook.ParticipantJoined)
            {
                // The token was issued to a member, but they may have been removed since.
                if (await db.IsMemberAsync(conversationId, participant.UserId, ct))
                {
                    await PublishAsync(calls.Join(conversationId, participant));
                }
                else
                {
                    await TryDisconnectAsync(conversationId, participant.UserId);
                }
            }
        }
    }

    /// <summary>
    /// Disconnects a user who is no longer a member from the conversation's call.
    /// </summary>
    public async Task RemoveFormerMemberAsync(Guid conversationId, Guid userId)
    {
        if (calls.Find(conversationId)?.ParticipantIds.Contains(userId) == true)
        {
            await TryDisconnectAsync(conversationId, userId);
        }
    }

    /// <summary>
    /// Tells users who were just added to a conversation about its running call, if there is one.
    /// </summary>
    public async Task AnnounceToAsync(Guid conversationId, IEnumerable<Guid> userIds)
    {
        if (calls.Find(conversationId) is { } call)
        {
            await gateway.SendToUsersAsync(
                userIds, GatewayEnvelope.Create(GatewayEvents.CallStarted, call), CancellationToken.None);
        }
    }

    /// <summary>
    /// Corrects the running calls from LiveKit's rooms. This finds calls that were running before this server started,
    /// and makes up for webhooks that never arrived.
    /// </summary>
    public async Task SyncAsync(CancellationToken ct)
    {
        var version = calls.Version;
        var actual = new Dictionary<Guid, CallSnapshot>();
        foreach (var room in await liveKit.ListRoomsAsync(ct))
        {
            if (!Guid.TryParse(room.Name, out var conversationId))
            {
                continue;
            }

            var memberIds = await db.MemberIdsAsync(conversationId, ct);
            var participants = new List<CallParticipant>();
            var screens = new List<ScreenShare>();
            foreach (var info in (await liveKit.ListParticipantsAsync(room.Name, ct)).OrderBy(p => p.JoinedAt))
            {
                if (!info.IsActive || ToParticipant(info) is not { } participant)
                {
                    continue;
                }

                if (memberIds.Contains(participant.UserId))
                {
                    participants.Add(participant);
                    screens.AddRange((info.Tracks ?? [])
                        .Where(t => t.IsScreenShare && t.Sid is not null)
                        .Select(t => new ScreenShare(participant, t.Sid!)));
                }
                else
                {
                    await TryDisconnectAsync(conversationId, participant.UserId);
                }
            }

            if (participants.Count > 0)
            {
                actual[conversationId] = new CallSnapshot(
                    DateTimeOffset.FromUnixTimeSeconds(room.CreationTime), participants, screens);
            }
        }

        foreach (var change in calls.Reconcile(actual, version))
        {
            await PublishAsync(change);
        }
    }

    private static CallParticipant? ToParticipant(LiveKitParticipant? info) =>
        Guid.TryParse(info?.Identity, out var userId) && info.Sid is { } sid ? new CallParticipant(userId, sid) : null;

    /// <summary>
    /// Not cancellable: the registry has changed already, so members must hear about it.
    /// </summary>
    private async Task PublishAsync(CallChange? change)
    {
        if (change is null)
        {
            return;
        }

        var call = change.Call;
        var envelope = change.Kind switch
        {
            CallChangeKind.Started => GatewayEnvelope.Create(GatewayEvents.CallStarted, call),
            CallChangeKind.ParticipantJoined => GatewayEnvelope.Create(
                GatewayEvents.CallParticipantJoined, new CallParticipantData(change.UserId!.Value, call)),
            CallChangeKind.ParticipantLeft => GatewayEnvelope.Create(
                GatewayEvents.CallParticipantLeft, new CallParticipantData(change.UserId!.Value, call)),
            CallChangeKind.Updated => GatewayEnvelope.Create(GatewayEvents.CallUpdated, call),
            _ => GatewayEnvelope.Create(GatewayEvents.CallEnded, new CallEndedData(call.Id, call.ConversationId)),
        };
        var memberIds = await db.MemberIdsAsync(call.ConversationId, CancellationToken.None);
        await gateway.SendToUsersAsync(memberIds, envelope, CancellationToken.None);
    }

    /// <summary>
    /// If LiveKit can't be reached, the next <see cref="SyncAsync"/> tries again.
    /// </summary>
    private async Task TryDisconnectAsync(Guid conversationId, Guid userId)
    {
        try
        {
            await liveKit.RemoveParticipantAsync($"{conversationId}", $"{userId}", CancellationToken.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            LogDisconnectFailed(logger, ex, userId, conversationId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not disconnect user {UserId} from the call in {ConversationId}")]
    private static partial void LogDisconnectFailed(ILogger logger, Exception ex, Guid userId, Guid conversationId);
}
