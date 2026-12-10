using System.Net.WebSockets;
using System.Text.Json;

namespace Hollow.Server.Infrastructure.Gateway;

/// <summary>
/// One open WebSocket. Sends are serialized because WebSocket allows only one send at a time.
/// </summary>
public sealed class GatewayConnection(Guid userId, WebSocket socket) : IDisposable
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public Guid Id { get; } = Guid.CreateVersion7();
    public Guid UserId { get; } = userId;
    public WebSocket Socket { get; } = socket;

    public async Task SendAsync(GatewayEnvelope envelope, CancellationToken ct = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, GatewayEnvelope.JsonOptions);

        await _sendLock.WaitAsync(ct);
        try
        {
            if (Socket.State == WebSocketState.Open)
            {
                await Socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public void Dispose() => _sendLock.Dispose();
}
