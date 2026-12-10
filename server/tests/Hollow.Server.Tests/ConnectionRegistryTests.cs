using System.Net.WebSockets;
using Hollow.Server.Infrastructure.Gateway;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hollow.Server.Tests;

public sealed class ConnectionRegistryTests
{
    private readonly ConnectionRegistry _registry = new(NullLogger<ConnectionRegistry>.Instance);

    [Fact]
    public void Tracks_multiple_connections_per_user_and_cleans_up()
    {
        var user = Guid.CreateVersion7();
        using var a = new GatewayConnection(user, new FakeSocket());
        using var b = new GatewayConnection(user, new FakeSocket());

        _registry.Add(a);
        _registry.Add(b);
        Assert.Equal(2, _registry.GetConnections(user).Count);
        Assert.True(_registry.IsOnline(user));

        _registry.Remove(a);
        Assert.Single(_registry.GetConnections(user));

        _registry.Remove(b);
        Assert.False(_registry.IsOnline(user));
        Assert.Equal(0, _registry.ConnectionCount);
    }

    private sealed class FakeSocket : WebSocket
    {
        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override WebSocketState State => WebSocketState.Open;
        public override string? SubProtocol => null;
        public override void Abort() { }
        public override Task CloseAsync(WebSocketCloseStatus s, string? d, CancellationToken ct) => Task.CompletedTask;
        public override Task CloseOutputAsync(WebSocketCloseStatus s, string? d, CancellationToken ct) => Task.CompletedTask;
        public override void Dispose() { }
        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> b, CancellationToken ct) => throw new NotSupportedException();
        public override Task SendAsync(ArraySegment<byte> b, WebSocketMessageType t, bool e, CancellationToken ct) => Task.CompletedTask;
    }
}
