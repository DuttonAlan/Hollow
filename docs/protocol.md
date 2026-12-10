# Gateway protocol

Clients keep one WebSocket open to the server for real-time events:

```
ws(s)://<server>/ws
```

Authentication is added in M1 (#13). Until then every connection is an anonymous user of its own.

## Envelope

Every frame in both directions is a UTF-8 JSON text frame:

```json
{ "type": "event.name", "data": { } }
```

- `type` (string, required): what the frame is.
- `data` (object, optional): event-specific payload. Property names are camelCase.

Binary frames are rejected with an `error`. Frames over 64 KiB close the connection with status 1009.

## Keepalive

There are two layers:

1. **Protocol pings.** The server sends WebSocket ping frames every 20 s and closes the connection if no pong comes back within 20 s. Browsers and webviews answer these automatically.
2. **Application heartbeat.** Webviews can't see protocol pings, so clients send a `ping` every `heartbeatIntervalMs` (from `hello`) to notice dead connections themselves. Treat a missing `pong` as a broken connection.

## Server → client

### `hello`

Sent once, right after the connection opens.

```json
{ "type": "hello", "data": { "connectionId": "0193…", "heartbeatIntervalMs": 30000 } }
```

### `pong`

Answer to `ping`. `data` is the `data` the client sent, unchanged, so clients can put a timestamp in it to measure latency.

### `error`

The server couldn't handle a frame. The connection stays open.

```json
{ "type": "error", "data": { "code": "unknown_type", "message": "Unknown event type 'foo'." } }
```

| code | meaning |
|---|---|
| `invalid_envelope` | Not JSON, or no `type` |
| `unknown_type` | `type` is not a client → server event |
| `unsupported_frame` | Binary frame |

## Client → server

### `ping`

```json
{ "type": "ping", "data": { "sentAt": 1234.5 } }
```

`data` is optional and echoed back in `pong`.
