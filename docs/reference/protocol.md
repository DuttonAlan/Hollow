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
  "user": { "id": "0193…", "username": "alice", "displayName": "Alice", "avatarId": null, "availability": "online", "customStatus": null, "isAdmin": false }
}
```

- **Access token**: a JWT valid for 15 minutes. Send it as `Authorization: Bearer <token>`, or as the `access_token` query parameter when opening the gateway.
- **Refresh token**: valid for 30 days and works **once**. `POST /auth/refresh` returns a new pair and invalidates the old refresh token. Presenting an already-used refresh token again revokes the whole session (that token and every token refreshed from it), so a copied token stops working for both holders.
- **Retrying a refresh**: if the answer never arrived, the client can send the same refresh token again within 5 minutes (`Auth:RefreshRetrySeconds`), as long as the token from the lost answer hasn't been used. It gets a new pair, and the lost token becomes invalid. Presenting that one later revokes the session, so clients must not send two refreshes with the same token at once.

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
| `POST /auth/password` | `{ currentPassword, newPassword }` | 200 tokens · 400 wrong current password or invalid new one. Needs an access token |
| `GET /users/me` | | 200 current user |
| `GET /users?search=&limit=` | | 200 users whose username contains `search`, prefix matches first, without the caller. `limit` 1–50, default 20 |
| `PUT /users/{id}/pin` | | 204 · 400 own ID · 404 unknown user |
| `DELETE /users/{id}/pin` | | 204 · 404 unknown user |

- Usernames are 3–32 characters from `a–z 0–9 . _ -`, compared and stored lower-case. Display names are 1–64 characters; passwords at least 8.
- Invite codes look like `K7QF-M2XA-9PRT` and are accepted in any case, with or without dashes.
- `/auth/*` is rate-limited per client IP (`Auth:RateLimitPerMinute`, 429 when exceeded).
- **Changing the password** ends all of the user's sessions, on every device, and returns tokens for a new one. Access tokens already given out keep working until they expire, and so do open gateway connections.
- **Pins**: each user can pin other users, which only they see. Pinning someone who is pinned already, or unpinning someone who isn't, changes nothing. The list is in [`ready`](#ready), and changes reach the user's other devices as [`pin.updated`](#pinupdated).

### Profiles and statuses

A user, as everyone sees them. The current user (`GET /users/me`, `user` in tokens and in [`ready`](#ready)) also has `isAdmin`.

```json
{
  "id": "0193…",
  "username": "alice",
  "displayName": "Alice",
  "avatarId": "0193…",
  "avatarColor": 3,
  "availability": "away",
  "customStatus": { "emoji": "🎮", "text": "Playing until 10", "expiresAt": "2026-12-10T22:00:00+00:00" }
}
```

| Request | Body | Response |
|---|---|---|
| `PATCH /users/me` | `{ displayName }` | 200 current user · 400 invalid name |
| `PUT /users/me/status` | `{ availability, emoji, text, expiresAt }` | 200 current user · 400 invalid field |
| `PUT /users/me/avatar` | `multipart/form-data` with one `file`, and `cropX`, `cropY`, `cropSize` | 200 current user · 400 not an image or invalid square · 413 too large |
| `DELETE /users/me/avatar` | | 200 current user |
| `PUT /users/me/avatar-color` | `{ color }` | 200 current user · 400 not 1–8 |
| `GET /avatars/{id}` | | 200 a WebP image · 404 |

- Every change reaches everyone, the user's own devices too, as [`user.updated`](#userupdated).
- **Availability** is `online`, `away` or `doNotDisturb` (default `online`). It is the user's choice and says nothing about whether they are connected, which is [presence](#presenceupdated); clients only show it while the user is online. Clients of a user in `doNotDisturb` show no notifications and don't ring.
- **Avatar color**: `avatarColor` is the color behind the user's initial while they have no picture, one of 8 that clients know, numbered from 1. A new user gets the color the fewest users have (the lowest number on a tie), so nobody shares one until there are more than 8 users, and can choose another.
- **Custom status**: `emoji` is one emoji (a sequence such as a flag or a family counts as one), `text` is trimmed and up to 128 characters. Either may be empty, and leaving out both clears the status. `expiresAt` (optional) must be in the future; at that time the server clears the status and sends `user.updated`, within 30 seconds. Until then, an expired status is already left out of answers, where `customStatus` is null.
- **Pictures**: `avatarId` is null without one. The server cuts the square `cropX`, `cropY`, `cropSize` out of the uploaded JPEG, PNG, GIF or WebP image, in pixels of the image with its orientation applied, and stores it as WebP, at most 256 pixels wide, without the image's metadata. A square reaching past the image is moved and shrunk to fit; without the three fields, the largest square in the middle is used. The size limit is that of [attachments](#attachments).
- A new picture gets a new ID, and the old one is deleted, so a picture never changes: `GET /avatars/{id}` is served with `Cache-Control: private, max-age=31536000, immutable`. Any signed-in user may fetch a picture, of a user or of a [group](#groups).

### Invites (admins only, 403 otherwise)

| Request | Body | Response |
|---|---|---|
| `GET /invites` | | 200 unused, unexpired invites |
| `POST /invites` | `{ expiresInHours }` (1–720, default 168) | 201 `{ id, code, createdAt, expiresAt }` |
| `DELETE /invites/{id}` | | 204 · 404 unknown or already used |

### Invite links

An invite is shared as a link to the server: `https://<server>/invite/<code>`.

| Request | Response |
|---|---|
| `GET /invite/{code}` | 200 HTML page · 404 if the code doesn't have the shape of an invite code |

- No sign-in. The code is normalized like at registration, but not looked up: the page looks the same for a used or expired code, and registering tells.
- The page offers to open Hollow with `hollow://invite?server=<server>&code=<code>`, both URL-encoded. `server` is the page's own address up to `/invite`, so it is the address the link was shared with. It also links to [`Invites:DownloadUrl`](configuration.md#invites) and shows the address and code for typing them in.
- It is sent with `Referrer-Policy: no-referrer`, `Cache-Control: no-store`, `X-Robots-Tag: noindex` and a Content-Security-Policy that only runs its own script.

### Conversations and messages

A conversation:

```json
{
  "id": "0193…",
  "kind": "group",
  "name": "Weekend",
  "ownerId": "0193…",
  "avatarId": null,
  "members": [{ "id": "0193…", "username": "alice", "displayName": "Alice", … }],
  "lastMessage": { "id": "0193…", "conversationId": "0193…", "authorId": "0193…", "content": "hi", "attachments": [], "replyTo": null, "reactions": [], "pin": null, "createdAt": "…", "editedAt": null, "nonce": null },
  "lastActivityAt": "2026-12-10T18:00:00+00:00",
  "unreadCount": 2,
  "isMuted": false,
  "isHidden": false
}
```

- `kind` is `direct` or `group`. Direct conversations have no `name` and no `ownerId`; clients show the other member.
- `members` are [users](#profiles-and-statuses), sorted by when they joined.
- `avatarId` is the group's [picture](#profiles-and-statuses), or null. It is always null for direct conversations, which clients show with the other member's picture.
- `lastActivityAt` is the time of the latest message, or of creation if there is none.
- `unreadCount` is the number of messages from others after the caller's read position, so it differs per member.
- `isMuted` is whether the caller turned notifications off for it. It also differs per member. The server sends the same events either way, and clients don't ring or notify, except for messages that mention the caller.
- `isHidden` is whether the caller removed it from their conversation list. It differs per member, deletes nothing, and the next message in the conversation clears it for everyone.
- `editedAt` on a message is the time of its latest edit, or null.
- `attachments` on a message are its [files](#attachments), in the order the sender gave them.
- `replyTo` on a message is the message it answers, as `{ id, authorId, content, attachmentCount }`, where `content` is only its first 200 characters. It is null if the message answers none, or if the answered message was deleted.
- `reactions` on a message are `{ userId, emoji }` pairs, in the order they were added. Clients group them by emoji.
- `pin` on a message is `{ userId, pinnedAt }` while it is [pinned](#pinned-messages-and-search) to its conversation: who pinned it and when. Otherwise null.

| Request | Body | Response |
|---|---|---|
| `GET /conversations` | | 200 the caller's conversations, most recently active first |
| `POST /conversations/direct` | `{ userId }` | 201 new conversation · 200 the existing one with that user · 400 own ID · 404 unknown user |
| `GET /conversations/{id}/messages?before=&after=&around=&limit=` | | 200 `{ messages, authors, hasMore, hasNewer }` · 400 more than one of `before`, `after` and `around` |
| `POST /conversations/{id}/messages` | `{ content, nonce, attachmentIds, replyToId }` | 201 the message |
| `POST /conversations/{id}/read` | `{ messageId }` | 204 |
| `POST /conversations/read` | | 204, marks all of the caller's conversations as read |
| `POST /conversations/{id}/mute` | `{ muted }` | 204 |
| `POST /conversations/{id}/hide` | `{ hidden }` | 204 |
| `PATCH /messages/{id}` | `{ content }` | 200 the message · 403 not the author |
| `DELETE /messages/{id}` | | 204 · 403 not the author |
| `PUT /messages/{id}/reactions/{emoji}` | | 204 · 400 not one emoji, an unknown custom emoji, or too many different ones |
| `DELETE /messages/{id}/reactions/{emoji}` | | 204, removes the caller's own |

- Conversations the caller isn't a member of answer 404 on every endpoint, and so do the messages in them, even ones the caller wrote.
- **Pagination**: `messages` holds up to `limit` (1–100, default 50) messages, oldest first: the newest ones, or the ones older than the message ID `before`, or the ones newer than `after`, or half of them older than `around` and the rest from `around` on, which opens a conversation at a message. The IDs needn't belong to existing messages: as [time-ordered IDs](../explanation/time-ordered-ids.md), they stand for a moment. `hasMore` says whether there are older messages than the page, `hasNewer` whether there are newer ones. To load further back, pass the first message's ID as `before` while `hasMore` is true; to load forward, pass the last one's as `after` while `hasNewer` is true. `authors` are the users who wrote the messages on the page, wrote the messages they answer or pinned them, including ones who are no longer members.
- **Sending**: `content` is trimmed and must be 1–4000 characters, or 0–4000 if there are attachments. `attachmentIds` (optional) are up to 10 files the caller uploaded and hasn't sent yet; otherwise the answer is 400 and nothing is sent. `replyToId` (optional) is a message in the same conversation that this one answers; any other ID is answered with 400. `nonce` is any string up to 64 characters that the client picks; the server doesn't store it but returns it in the response and in the `message.created` event, so the sender can match its optimistic copy whichever arrives first.
- **Reading**: each member has a read position per conversation. `POST …/read` moves it to `messageId`, or to the newest existing message before that one if it was deleted. It never moves back. `POST /conversations/read` moves it to the newest message in every conversation of the caller. Sending a message moves the sender's position to that message.
- **Editing** follows the same rules for `content` as sending. Saving unchanged content doesn't count as an edit. Attachments can't be changed.
- **Deleting** removes the message, its files and its reactions for everyone and can't be undone. Replies to it stay, with `replyTo` null.
- **Reactions**: any member can react to any message in the conversation. `{emoji}` is one URL-encoded emoji, such as `%F0%9F%91%8D` for 👍: a single character as people see it (sequences such as flags, families, keycaps and skin tones count as one), at most 32 UTF-16 code units. It can also be a [custom emoji](#custom-emoji) as `:name:`, which must exist when it is added. A user can add several different emoji to a message, each once, and a message can have at most 20 different emoji. Adding one that is there already or removing one that isn't changes nothing and answers 204 without an event.
- Content is markdown, rendered by the client. A **mention** is `@` and a username, such as `@alice`, at the start of the text or after a character that isn't a letter, digit, `.`, `_`, `-` or `@`. Usernames never change, so the text stays valid; clients show known users by their display name. The server treats mentions as plain text. So are [custom emoji](#custom-emoji), written as `:name:`.

### Pinned messages and search

Any member can pin any message to its conversation, so that it is easy to find again, and unpin any pinned one. A conversation can have at most 50 pinned messages. Deleting a message also removes its pin.

| Request | Body | Response |
|---|---|---|
| `GET /conversations/{id}/pins` | | 200 `{ messages, users }` |
| `PUT /messages/{id}/pin` | | 204 · 400 the conversation has 50 pinned messages |
| `DELETE /messages/{id}/pin` | | 204 |
| `GET /search/messages?q=&conversationId=&before=&limit=` | | 200 `{ messages, users, hasMore }` · 400 no words, more than 200 characters or more than 10 words |

- **Pinned messages**: the list holds them, most recently pinned first. `users` are the users who wrote them, wrote the messages they answer or pinned them. Pinning a message that is pinned already (which keeps who pinned it first) or unpinning one that isn't changes nothing and answers 204 without an event.
- **Search**: `q` is split into words at spaces, and a message matches when each word appears in its text or in the name of one of its files, in any case and also inside longer words: `voice` finds "Invoice.pdf". Markdown counts as text. Without `conversationId` it searches all of the caller's conversations, with it only that one (404 if the caller isn't a member). `messages` holds up to `limit` (1–50, default 25) matches, newest first; while `hasMore` is true, pass the last one's ID as `before` for older ones. `users` are the users who wrote them or the messages they answer.

### Images of a conversation

Every conversation's images in one place, for browsing them apart from the chat. Images count if the server made a thumbnail of them; other files don't appear.

| Request | Body | Response |
|---|---|---|
| `GET /conversations/{id}/images?before=&limit=` | | 200 `{ images, users, hasMore }` |

```json
{
  "images": [
    {
      "image": { "id": "0193…", "fileName": "lake.jpg", "contentType": "image/jpeg", "sizeBytes": 482113, "width": 4032, "height": 3024 },
      "messageId": "0193…",
      "authorId": "0193…",
      "sentAt": "2026-12-12T18:02:11.512345+00:00"
    }
  ],
  "users": [ … ],
  "hasMore": true
}
```

- `images` are newest message first, and in their order within a message. `messageId` is the message the image was sent with, for opening it in the chat. 404 if the caller isn't a member.
- A page holds about `limit` (1–100, default 48) images, but always all images of its messages, so it can have up to 9 more. While `hasMore` is true, pass the last image's `messageId` as `before` for older ones.
- `users` are the users who sent them, including ones who are no longer members.
- There are no events of its own: new images arrive with [`message.created`](#messagecreated), and [`message.deleted`](#messagedeleted) removes a message's images.

### Attachments

A file is uploaded first, and then sent by passing its ID in `attachmentIds` of a message.

```json
{ "id": "0193…", "fileName": "photo.jpg", "contentType": "image/jpeg", "sizeBytes": 482113, "width": 4032, "height": 3024 }
```

| Request | Body | Response |
|---|---|---|
| `POST /attachments` | `multipart/form-data` with one `file` | 201 the attachment · 400 damaged image · 413 too large |
| `GET /attachments/{id}` | | 200 the file |
| `GET /attachments/{id}/thumbnail` | | 200 a WebP image, at most 800 pixels on its longest edge · 404 if `width` is null |
| `POST /attachments/{id}/link` | | 200 `{ url, expiresAt }` |
| `GET /attachments/{id}/download?expires=&signature=` | | 200 the file · 404 invalid or expired link |

- **Access**: members of the conversation a file was sent in can open it. Until it is sent, only the uploader can. Everyone else gets 404.
- **Links**: `url` is relative to the server's address, downloads the file without an access token, and works for one minute.
- **Size limit**: `maxAttachmentBytes` in [`ready`](#ready). Uploads that aren't sent within 24 hours are deleted (`Attachments:UnsentLifetimeHours`).
- **Images**: `width` and `height` are set for JPEG, PNG, GIF and WebP images that have a thumbnail, with the photo's orientation applied. They are null for all other files, including images that can't be decoded or have more than 64 million pixels.
- **Metadata** (EXIF, XMP, IPTC, comments) is removed from JPEG, PNG, GIF and WebP files, except for the orientation, so `sizeBytes` can be smaller than the upload. Other formats, such as HEIC, TIFF, PDF and videos, are stored unchanged.
- **Names** lose folders and control characters, and are shortened to 255 characters. `contentType` is detected from the content for these four image formats and follows from the file extension otherwise.
- **Headers**: images with a thumbnail are served with `Content-Disposition: inline`, everything else and every download link with `attachment`. All responses have `X-Content-Type-Options: nosniff`, an `ETag`, and support range requests.

### Groups

| Request | Body | Response |
|---|---|---|
| `POST /conversations/group` | `{ name, memberIds }` | 201 the conversation, owned by the caller · 400 invalid name or members |
| `PATCH /conversations/{id}` | `{ name }` | 200 the conversation · 400 invalid name · 403 not the owner |
| `POST /conversations/{id}/members` | `{ memberIds }` | 200 the conversation · 400 unknown users or too many · 403 not the owner |
| `DELETE /conversations/{id}/members/{userId}` | | 204 · 403 not the owner · 404 not a member |
| `PUT /conversations/{id}/avatar` | as `PUT /users/me/avatar` | 200 the conversation · 400 not an image · 403 not the owner · 413 too large |
| `DELETE /conversations/{id}/avatar` | | 200 the conversation · 403 not the owner |

- Names are trimmed and must be 1–100 characters. A group has at most 100 members and is created with at least one besides the caller. The caller's own ID and duplicates in `memberIds` are ignored, as are users who are members already.
- Added members can read the whole history. All of it starts as read.
- **Leaving**: any member can delete themselves from the members. If the owner leaves, the longest-standing member becomes the owner. When the last member leaves, the group, its messages, their files and its picture are deleted.
- **Pictures** are made as for [profiles](#profiles-and-statuses). Members hear about a new one as `conversation.updated`.
- Direct conversations answer 403 to all of these: they can't be renamed or left, and their members are fixed.

### Calls

Each conversation has one LiveKit room for voice calls. A client gets a token here and then connects to LiveKit with its SDK. The first one to join starts the call, and it ends when the last one leaves.

| Request | Body | Response |
|---|---|---|
| `POST /conversations/{id}/call/token` | | 200 `{ url, token }` |

- `url` is LiveKit's address and `token` a LiveKit access token. It works for connecting for 2 minutes and allows receiving everything in the room and sending a microphone and a screen with its audio (LiveKit's track sources `microphone`, `screen_share` and `screen_share_audio`).
- The room is named after the conversation's ID, and participants' identities are their user IDs. A user who joins on a second device is disconnected on the first.
- Members who leave or are removed from a group are also disconnected from its call.

A running call:

```json
{ "id": "0193…", "conversationId": "0193…", "startedBy": "0193…", "startedAt": "2026-12-11T18:00:00+00:00", "participantIds": ["0193…"], "screenSharerIds": [] }
```

`participantIds` are in the order they joined, `screenSharerIds` (the participants who share a screen) in the order they started sharing. A participant who reconnects with a new connection has to share again.

### Custom emoji

The server's own emoji, which anyone can add and delete. Messages and reactions write one as `:name:`; the server keeps that text as it is, so after an emoji is deleted its name shows as text, and an emoji added later with the same name takes its place.

| Request | Body | Response |
|---|---|---|
| `POST /emoji` | `multipart/form-data` with one `file` and a `name` | 200 the emoji · 400 invalid or taken name, not an image, animation too large or 250 emoji already · 413 too large |
| `GET /emoji/{id}` | | 200 a GIF if `isAnimated`, a WebP otherwise · 404 |
| `DELETE /emoji/{id}` | | 204 · 404 |

```json
{ "id": "0193…", "name": "party_ghost", "isAnimated": false, "createdById": "0193…", "createdAt": "2026-12-11T18:00:00+00:00" }
```

- **Names** are 2–30 lower-case letters, digits and underscores, unique on the server. The name is trimmed, colons around it are dropped and capitals are made lower-case.
- **Pictures**: a GIF with several frames is kept with them, without its metadata, if it is at most 256 KB and 256 × 256 pixels; a larger animation is answered with 400. Any other image is made a WebP of at most 128 pixels on its longest edge, keeping its proportions. A picture never changes, so clients can keep it.
- `createdById` is null once that user is gone. Everyone hears about changes as [`emoji.created` and `emoji.deleted`](#emojicreated-emojideleted).

### Soundboard

Short sounds that anyone in a [call](#calls) can play to everyone in it. Anyone can add and delete them. The server only takes WAV, so it can tell a sound's length exactly; clients convert other formats before uploading.

| Request | Body | Response |
|---|---|---|
| `POST /sounds` | `multipart/form-data` with one `file`, a `name` and optionally an `emoji` | 200 the sound · 400 invalid name or emoji, not a fitting WAV, longer than 5 seconds or 50 sounds already · 413 over 1 MB |
| `GET /sounds/{id}` | | 200 a WAV file · 404 |
| `DELETE /sounds/{id}` | | 204 · 404 |

```json
{ "id": "0193…", "name": "Airhorn", "emoji": "📯", "durationMs": 1500, "createdById": "0193…", "createdAt": "2026-12-11T18:00:00+00:00" }
```

- `name` is trimmed and must be 1–32 characters. `emoji` is one emoji, as for reactions but not a custom one, or empty for none.
- `file` is a WAV of 16-bit PCM, mono or stereo, at 8000–48000 Hz, of at most 5 seconds. The server stores only its format and samples, dropping any other chunks such as metadata. A sound never changes, so clients can keep it.
- Playing a sound goes through the gateway: [`sound.play`](#soundplay) and [`sound.played`](#soundplayed). Everyone hears about changes to the soundboard as [`sound.created` and `sound.deleted`](#soundcreated-sounddeleted).

### LiveKit webhooks

`POST /livekit/webhook` receives [LiveKit's webhooks](https://docs.livekit.io/intro/basics/rooms-participants-tracks/webhooks-events/). The `Authorization` header must hold a token signed with the LiveKit API secret that contains the SHA-256 hash of the body; otherwise the answer is 401. The server uses `participant_joined`, `participant_left`, `track_published`, `track_unpublished` (for screens, track source `SCREEN_SHARE`) and `room_finished`, and answers 200 to all others.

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

After losing the connection, clients connect again with growing delays. Everything they need to catch up is in [`ready`](#ready).

### Server → client

#### `hello`

Sent once, right after the connection opens.

```json
{ "type": "hello", "data": { "connectionId": "0193…", "heartbeatIntervalMs": 30000 } }
```

#### `ready`

Sent once, right after `hello`: the signed-in user, their conversations (same shape and order as `GET /conversations`), the [calls](#calls) running in them, who is [online](#presenceupdated), everyone on the server, the users they [pinned](#accounts), the server's [custom emoji](#custom-emoji) and [sounds](#soundboard), and the largest file the server accepts. After a reconnect, clients replace their conversation list, calls, online users, users, pins, emoji and sounds with these and reload the messages they show, as messages may have been sent, edited or deleted in the meantime.

```json
{ "type": "ready", "data": { "user": { "id": "0193…", "username": "alice", "displayName": "Alice", …, "isAdmin": true }, "conversations": [ … ], "calls": [ … ], "onlineUserIds": ["0193…"], "users": [{ "id": "0193…", "username": "bob", "displayName": "Bob", … }], "pinnedUserIds": ["0193…"], "emoji": [ … ], "sounds": [ … ], "maxAttachmentBytes": 26214400 } }
```

`onlineUserIds` and `users` cover all users of the server, including the signed-in one. `users` are sorted by display name, `pinnedUserIds` by when they were pinned, `emoji` by name and `sounds` by when they were added. Other events can arrive between `hello` and `ready`. A `presence.updated` among them is newer than this list.

If the account no longer exists, the server closes the connection with status 1008 instead.

#### `conversation.created`

The user has a new conversation: they or someone else created it, or they were added to an existing group. `data` is the conversation. Sent to every member's connections when it is created, and to the added user's when they are added.

#### `conversation.updated`

The conversation changed. `data` is the whole conversation as this user sees it, which replaces the one they have. Sent

- to every member after a rename, a change of owner, or a deleted message (which can change `lastMessage`, `lastActivityAt` and `unreadCount`);
- only to the user's own connections when they mark it as read (also with `POST /conversations/read`, once for each conversation that changed), mute or unmute it, hide or show it, so their other devices follow.

New messages don't cause this event: clients update `lastMessage`, `lastActivityAt` and `unreadCount` from `message.created`, and clear `isHidden`. Events from simultaneous requests can arrive in either order, so this one may carry an older `lastMessage` than a `message.created` before it.

#### `member.added`

Someone was added to a group. Sent to the members who were there before, once per added user; the added user gets `conversation.created`.

```json
{ "type": "member.added", "data": { "conversationId": "0193…", "member": { "id": "0193…", "username": "carol", "displayName": "Carol", … } } }
```

#### `member.removed`

Someone left a group or was removed. Sent to the remaining members and to that user, who no longer has access to the conversation. If the owner left, `conversation.updated` with the new owner follows.

```json
{ "type": "member.removed", "data": { "conversationId": "0193…", "userId": "0193…" } }
```

#### `message.created`

A message was sent in one of the user's conversations, by anyone including the user. `data` is the message, with the sender's `nonce`. Sent to every member's connections, so the sender's other devices see it too.

```json
{ "type": "message.created", "data": { "id": "0193…", "conversationId": "0193…", "authorId": "0193…", "content": "hi", "attachments": [], "replyTo": null, "reactions": [], "pin": null, "createdAt": "…", "editedAt": null, "nonce": "4f9c…" } }
```

#### `message.updated`

A message was edited. `data` is the message with its new `content` and `editedAt`. Sent to every member's connections.

#### `message.deleted`

A message was deleted. Sent to every member's connections, followed by `conversation.updated`.

```json
{ "type": "message.deleted", "data": { "conversationId": "0193…", "id": "0193…" } }
```

#### `reaction.added`, `reaction.removed`

A member added or removed a reaction. Sent to every member's connections, the reacting user's too.

```json
{ "type": "reaction.added", "data": { "conversationId": "0193…", "messageId": "0193…", "userId": "0193…", "emoji": "👍" } }
```

#### `message.pinned`, `message.unpinned`

A member pinned or unpinned a message. `pin` is the message's new [`pin`](#pinned-messages-and-search), null for `message.unpinned`. Sent to every member's connections, the pinning user's too.

```json
{ "type": "message.pinned", "data": { "conversationId": "0193…", "messageId": "0193…", "pin": { "userId": "0193…", "pinnedAt": "…" } } }
```

#### `typing.started`

Another member started typing or is still typing (see [`typing.start`](#typingstart)). Sent to the other members' connections, not to the typing user's own. Nothing ends it: clients show it for a few seconds after the last one, or until a message from that user arrives.

```json
{ "type": "typing.started", "data": { "conversationId": "0193…", "userId": "0193…" } }
```

#### `call.started`

A [call](#calls) started in one of the user's conversations. `data` is the call. Sent to every member's connections, including those of the user who started it, and to users who are added to a group while a call is running. Clients ring on this event, unless the user started the call, is in it or muted the conversation.

#### `call.participant_joined`, `call.participant_left`

Someone else joined the call or left it, and the call goes on. `userId` is who, and `call` is the call after that, which replaces the one the client has. Sent to every member's connections. The first participant only causes `call.started`, the last one only `call.ended`.

```json
{ "type": "call.participant_joined", "data": { "userId": "0193…", "call": { "id": "0193…", … } } }
```

#### `call.updated`

Someone in the call started or stopped sharing a screen. `data` is the call, which replaces the one the client has. Sent to every member's connections. Joining and leaving don't cause this event: their events carry the call, without the screen of a participant who left.

#### `call.ended`

The last participant left. `id` is the call's ID. Sent to every member's connections.

```json
{ "type": "call.ended", "data": { "id": "0193…", "conversationId": "0193…" } }
```

#### `presence.updated`

A user came online or went offline. Sent to every connection on the server except that user's own.

```json
{ "type": "presence.updated", "data": { "userId": "0193…", "isOnline": true } }
```

A user is online while at least one of their devices is connected, and for another 10 seconds after the last one disconnects (`Gateway:OfflineDelaySeconds`). Reconnecting within that time sends nothing.

#### `user.created`

Someone registered. `data` is the new user. Sent to every connection on the server.

```json
{ "type": "user.created", "data": { "id": "0193…", "username": "dave", "displayName": "Dave", … } }
```

#### `user.updated`

Someone changed their display name, picture or status, or their custom status expired. `data` is the [user](#profiles-and-statuses) as they are now. Sent to every connection on the server, including the user's own.

```json
{ "type": "user.updated", "data": { "id": "0193…", "username": "dave", "displayName": "Dave", "availability": "doNotDisturb", … } }
```

#### `pin.updated`

The user pinned or unpinned someone. Sent to the user's own connections, including the one that made the change.

```json
{ "type": "pin.updated", "data": { "userId": "0193…", "isPinned": true } }
```

#### `emoji.created`, `emoji.deleted`

Someone added or deleted a [custom emoji](#custom-emoji). `data` is the emoji, or `{ id }` when it was deleted. Sent to every connection on the server, including the user's own.

```json
{ "type": "emoji.deleted", "data": { "id": "0193…" } }
```

#### `sound.created`, `sound.deleted`

Someone added or deleted a sound of the [soundboard](#soundboard). `data` is the sound, or `{ id }` when it was deleted. Sent to every connection on the server, including the user's own.

#### `sound.played`

Another participant of a call played a sound of the soundboard (see [`sound.play`](#soundplay)). Sent to the connections of the call's other participants. A participant's connections on other devices receive it too, so clients only play it while they are in that call.

```json
{ "type": "sound.played", "data": { "conversationId": "0193…", "soundId": "0193…", "userId": "0193…" } }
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
| `invalid_data` | `data` is missing or doesn't have the fields the event needs |

### Client → server

#### `ping`

```json
{ "type": "ping", "data": { "sentAt": 1234.5 } }
```

`data` is optional and echoed back in `pong`.

#### `typing.start`

The user is typing in a conversation. Clients send it while the text changes, at most every few seconds. The server passes it on as [`typing.started`](#typingstarted) to the other members, at most once every 2 seconds per user and conversation, and ignores it for conversations the user isn't a member of.

```json
{ "type": "typing.start", "data": { "conversationId": "0193…" } }
```

#### `sound.play`

The user plays a sound of the [soundboard](#soundboard) in the call of a conversation. The server passes it on as [`sound.played`](#soundplayed) to the call's other participants, and ignores it if the user isn't in that call, the sound doesn't exist, or the user's previous sound was less than a second ago. Clients play the sound for their own user without waiting.

```json
{ "type": "sound.play", "data": { "conversationId": "0193…", "soundId": "0193…" } }
```
