using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Infrastructure.LiveKit;
using Hollow.Server.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// Runs the receive loop for one WebSocket connection.
/// </summary>
public sealed partial class GatewayHandler(
    ConnectionRegistry registry,
    CallRegistry calls,
    PresenceTracker presence,
    TypingRelay typing,
    SoundboardRelay soundboard,
    IServiceScopeFactory scopes,
    IOptions<GatewayOptions> options,
    IOptions<AttachmentOptions> attachmentOptions,
    ILogger<GatewayHandler> logger)
{
    public async Task RunAsync(WebSocket socket, Guid userId, CancellationToken ct)
    {
        using var connection = new GatewayConnection(userId, socket);
        registry.Add(connection);
        LogConnected(logger, connection.Id, userId);

        try
        {
            await connection.SendAsync(GatewayEnvelope.Create(GatewayEvents.Hello,
                new HelloData(connection.Id, options.Value.HeartbeatIntervalSeconds * 1000)), ct);

            var ready = await LoadReadyAsync(userId, ct);
            if (ready is null)
            {
                // The token is valid but the account no longer exists.
                await socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Unknown user", ct);
                return;
            }

            await connection.SendAsync(GatewayEnvelope.Create(GatewayEvents.Ready, ready), ct);
            await ReceiveLoopAsync(connection, ct);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            // Client vanished or the server is shutting down; nothing to report back.
        }
        finally
        {
            registry.Remove(connection);
            presence.Disconnected(userId);
            LogDisconnected(logger, connection.Id, socket.CloseStatus);
        }
    }

    private async Task<ReadyData?> LoadReadyAsync(Guid userId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HollowDbContext>();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return null;
        }

        presence.Connected(userId);

        var conversations = await db.ListForUserAsync(userId, ct);
        return new ReadyData(
            CurrentUserDto.From(user),
            conversations,
            [.. conversations.Select(c => calls.Find(c.Id)).OfType<CallDto>()],
            presence.OnlineUserIds,
            await db.ListUsersAsync(ct),
            await db.PinnedUserIdsAsync(userId, ct),
            await db.CustomEmoji.AsNoTracking().OrderBy(e => e.Name).Select(CustomEmojiDto.Projection).ToListAsync(ct),
            await db.Sounds.AsNoTracking().OrderBy(s => s.Id).Select(SoundDto.Projection).ToListAsync(ct),
            attachmentOptions.Value.MaxFileBytes);
    }

    private async Task ReceiveLoopAsync(GatewayConnection connection, CancellationToken ct)
    {
        var socket = connection.Socket;
        var buffer = new ArrayBufferWriter<byte>(4096);

        while (socket.State == WebSocketState.Open)
        {
            buffer.ResetWrittenCount();
            ValueWebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer.GetMemory(4096), ct);
                buffer.Advance(result.Count);

                if (buffer.WrittenCount > options.Value.MaxMessageBytes)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Message too big", ct);
                    return;
                }
            } while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, ct);
                return;
            }

            if (result.MessageType != WebSocketMessageType.Text)
            {
                await SendErrorAsync(connection, "unsupported_frame", "Only text frames are supported.", ct);
                continue;
            }

            GatewayEnvelope? envelope;
            try
            {
                envelope = JsonSerializer.Deserialize<GatewayEnvelope>(buffer.WrittenSpan, GatewayEnvelope.JsonOptions);
            }
            catch (JsonException)
            {
                envelope = null;
            }

            if (envelope is null || string.IsNullOrEmpty(envelope.Type))
            {
                await SendErrorAsync(connection, "invalid_envelope", "Expected { \"type\": string, \"data\": object }.", ct);
                continue;
            }

            await DispatchAsync(connection, envelope, ct);
        }
    }

    private Task DispatchAsync(GatewayConnection connection, GatewayEnvelope envelope, CancellationToken ct) =>
        envelope.Type switch
        {
            GatewayEvents.Ping => connection.SendAsync(new GatewayEnvelope(GatewayEvents.Pong, envelope.Data), ct),
            GatewayEvents.TypingStart => OnTypingStartAsync(connection, envelope, ct),
            GatewayEvents.SoundPlay => OnSoundPlayAsync(connection, envelope, ct),
            _ => SendErrorAsync(connection, "unknown_type", $"Unknown event type '{envelope.Type}'.", ct),
        };

    private Task OnTypingStartAsync(GatewayConnection connection, GatewayEnvelope envelope, CancellationToken ct)
    {
        TypingStartData? data;
        try
        {
            data = envelope.DataAs<TypingStartData>();
        }
        catch (JsonException)
        {
            data = null;
        }

        return data is { ConversationId: var conversationId } && conversationId != Guid.Empty
            ? typing.StartedAsync(connection.UserId, conversationId, ct)
            : SendErrorAsync(connection, "invalid_data", "Expected { \"conversationId\": string }.", ct);
    }

    private Task OnSoundPlayAsync(GatewayConnection connection, GatewayEnvelope envelope, CancellationToken ct)
    {
        SoundPlayData? data;
        try
        {
            data = envelope.DataAs<SoundPlayData>();
        }
        catch (JsonException)
        {
            data = null;
        }

        return data is { ConversationId: var conversationId, SoundId: var soundId }
            && conversationId != Guid.Empty && soundId != Guid.Empty
            ? soundboard.PlayAsync(connection.UserId, conversationId, soundId, ct)
            : SendErrorAsync(connection, "invalid_data", "Expected { \"conversationId\": string, \"soundId\": string }.", ct);
    }

    private static Task SendErrorAsync(GatewayConnection connection, string code, string message, CancellationToken ct) =>
        connection.SendAsync(GatewayEnvelope.Create(GatewayEvents.Error, new ErrorData(code, message)), ct);

    [LoggerMessage(Level = LogLevel.Information, Message = "Gateway connection {ConnectionId} opened for user {UserId}")]
    private static partial void LogConnected(ILogger logger, Guid connectionId, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Gateway connection {ConnectionId} closed ({CloseStatus})")]
    private static partial void LogDisconnected(ILogger logger, Guid connectionId, WebSocketCloseStatus? closeStatus);
}
