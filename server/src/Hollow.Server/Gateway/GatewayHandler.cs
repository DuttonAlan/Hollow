using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Hollow.Server.Gateway;

/// <summary>Runs the receive loop for one WebSocket connection.</summary>
public sealed partial class GatewayHandler(
    ConnectionRegistry registry,
    IOptions<GatewayOptions> options,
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

            await ReceiveLoopAsync(connection, ct);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            // Client vanished or the server is shutting down; nothing to report back.
        }
        finally
        {
            registry.Remove(connection);
            LogDisconnected(logger, connection.Id, socket.CloseStatus);
        }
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

    private static Task DispatchAsync(GatewayConnection connection, GatewayEnvelope envelope, CancellationToken ct) =>
        envelope.Type switch
        {
            GatewayEvents.Ping => connection.SendAsync(new GatewayEnvelope(GatewayEvents.Pong, envelope.Data), ct),
            _ => SendErrorAsync(connection, "unknown_type", $"Unknown event type '{envelope.Type}'.", ct),
        };

    private static Task SendErrorAsync(GatewayConnection connection, string code, string message, CancellationToken ct) =>
        connection.SendAsync(GatewayEnvelope.Create(GatewayEvents.Error, new ErrorData(code, message)), ct);

    [LoggerMessage(Level = LogLevel.Information, Message = "Gateway connection {ConnectionId} opened for user {UserId}")]
    private static partial void LogConnected(ILogger logger, Guid connectionId, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Gateway connection {ConnectionId} closed ({CloseStatus})")]
    private static partial void LogDisconnected(ILogger logger, Guid connectionId, WebSocketCloseStatus? closeStatus);
}
