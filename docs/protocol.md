# Protocol

Clients talk to the server in two ways: an [HTTP API](#http-api) for accounts and for reading and sending, and one [WebSocket gateway](#gateway) per client that pushes events as they happen.

JSON property names are camelCase, enums are camelCase strings (`"direct"`), times are ISO 8601 with offset, and IDs are UUIDv7 strings, so sorting IDs sorts by creation time.

## Authentication

Accounts are invite-only. Register, login and refresh all return the same pair of tokens:

```json
{
  "accessToken": "eyJ…",
  "accessTokenExpiresAt": "2026-12-10T18:15:00+00:00",
  "refreshToken": "q3V…",
  "refreshTokenExpiresAt": "2027-01-09T18:00:00+00:00",
  "user": { "id": "0193…", "username": "alice", "displayName": "Alice", "isAdmin": false }
}
```

- **Access token**: a JWT valid for 15 minutes. Send it as `Authorization: Bearer <token>`, or as the `access_token` query parameter when opening the gateway.
- **Refresh token**: valid for 30 days and works **once**. `POST /auth/refresh` returns a new pair and invalidates the old refresh token. Presenting an already-used refresh token again revokes the whole session (that token and every token refreshed from it), so a copied token stops working for both holders. Clients must therefore never send two refreshes with the same token.

When the server has no accounts, it logs a bootstrap invite code at startup. The account registered with it is an admin; admins create further invites.

## HTTP API

Errors use [RFC 9457 problem details](https://www.rfc-editor.org/rfc/rfc9457). Validation errors (400) list messages per request field under `errors`:

```json
{ "title": "One or more validation errors occurred.", "status": 400, "errors": { "username": ["This username is taken."] } }
```

### Accounts

| Request | Body | Response |
|---|---|---|
| `POST /auth/register` | `{ username, displayName, password, inviteCode }` | 200 tokens · 400 invalid field or invite |
| `POST /auth/login` | `{ username, password }` | 200 tokens · 401 |
| `POST /auth/refresh` | `{ refreshToken }` | 200 tokens · 401 invalid, expired or already used |
| `POST /auth/logout` | `{ refreshToken }` | 204, ends that session |
| `GET /users/me` | | 200 current user |
| `GET /users?search=&limit=` | | 200 users whose username contains `search`, prefix matches first, without the caller. `limit` 1–50, default 20 |

- Usernames are 3–32 characters from `a–z 0–9 . _ -`, compared and stored lower-case. Display names are 1–64 characters; passwords at least 8.
- Invite codes look like `K7QF-M2XA-9PRT` and are accepted in any case, with or without dashes.
- `/auth/*` is rate-limited per client IP (`Auth:RateLimitPerMinute`, 429 when exceeded).

### Invites (admins only, 403 otherwise)

| Request | Body | Response |
|---|---|---|
| `GET /invites` | | 200 unused, unexpired invites |
| `POST /invites` | `{ expiresInHours }` (1–720, default 168) | 201 `{ id, code, createdAt, expiresAt }` |
| `DELETE /invites/{id}` | | 204 · 404 unknown or already used |

### Conversations and messages

A conversation:

```json
{
  "id": "0193…",
  "kind": "direct",
  "name": null,
  "members": [{ "id": "0193…", "username": "alice", "displayName": "Alice" }],
  "lastMessage": { "id": "0193…", "conversationId": "0193…", "authorId": "0193…", "content": "hi", "createdAt": "…", "nonce": null },
  "lastActivityAt": "2026-12-10T18:00:00+00:00"
}
```

`lastActivityAt` is the time of the latest message, or of creation. Direct conversations have no `name`; clients show the other member.

| Request | Body | Response |
|---|---|---|
| `GET /conversations` | | 200 the caller's conversations, most recently active first |
| `POST /conversations/direct` | `{ userId }` | 201 new conversation · 200 the existing one with that user · 400 own ID · 404 unknown user |
| `GET /conversations/{id}/messages?before=&limit=` | | 200 `{ messages, hasMore }` |
| `POST /conversations/{id}/messages` | `{ content, nonce }` | 201 the message |

- Conversations the caller isn't a member of answer 404 on every endpoint.
- **Pagination**: `messages` holds up to `limit` (1–100, default 50) messages older than the message ID `before` (or the newest, without `before`), oldest first. To load further back, pass the first message's ID as `before` while `hasMore` is true.
- **Sending**: `content` is trimmed and must be 1–4000 characters. `nonce` is any string up to 64 characters that the client picks; the server doesn't store it but returns it in the response and in the `message.created` event, so the sender can match its optimistic copy whichever arrives first.
- Content is markdown, rendered by the client.

## Gateway

```
ws(s)://<server>/ws?access_token=<access token>
```

Without a valid access token the upgrade is refused with 401. The token is checked only when connecting; an open connection stays open after the token expires. To reconnect, get a fresh access token first.

### Envelope

Every frame in both directions is a UTF-8 JSON text frame:

```json
{ "type": "event.name", "data": { } }
```

- `type` (string, required): what the frame is.
- `data` (object, optional): event-specific payload. Property names are camelCase.

Binary frames are rejected with an `error`. Frames over 64 KiB close the connection with status 1009.

### Keepalive

There are two layers:

1. **Protocol pings.** The server sends WebSocket ping frames every 20 s and closes the connection if no pong comes back within 20 s. Browsers and webviews answer these automatically.
2. **Application heartbeat.** Webviews can't see protocol pings, so clients send a `ping` every `heartbeatIntervalMs` (from `hello`) to notice dead connections themselves. Treat a missing `pong` as a broken connection.

### Server → client

#### `hello`

Sent once, right after the connection opens.

```json
{ "type": "hello", "data": { "connectionId": "0193…", "heartbeatIntervalMs": 30000 } }
```

#### `ready`

Sent once, right after `hello`: the signed-in user and their conversations (same shape and order as `GET /conversations`). After a reconnect, clients replace their conversation list with this one and reload messages they may have missed.

```json
{ "type": "ready", "data": { "user": { "id": "0193…", "username": "alice", "displayName": "Alice", "isAdmin": true }, "conversations": [ … ] } }
```

If the account no longer exists, the server closes the connection with status 1008 instead.

#### `conversation.created`

A conversation the user is a member of was created, by them or by someone else. `data` is the conversation. Sent to every member's connections.

#### `message.created`

A message was sent in one of the user's conversations, by anyone including the user. `data` is the message, with the sender's `nonce`. Sent to every member's connections, so the sender's other devices see it too.

```json
{ "type": "message.created", "data": { "id": "0193…", "conversationId": "0193…", "authorId": "0193…", "content": "hi", "createdAt": "…", "nonce": "4f9c…" } }
```

#### `pong`

Answer to `ping`. `data` is the `data` the client sent, unchanged, so clients can put a timestamp in it to measure latency.

#### `error`

The server couldn't handle a frame. The connection stays open.

```json
{ "type": "error", "data": { "code": "unknown_type", "message": "Unknown event type 'foo'." } }
```

| code | meaning |
|---|---|
| `invalid_envelope` | Not JSON, or no `type` |
| `unknown_type` | `type` is not a client → server event |
| `unsupported_frame` | Binary frame |

### Client → server

#### `ping`

```json
{ "type": "ping", "data": { "sentAt": 1234.5 } }
```

`data` is optional and echoed back in `pong`.
