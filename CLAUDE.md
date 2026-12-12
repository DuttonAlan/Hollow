# CLAUDE.md

Hollow is a small, self-hosted chat and voice app for a group of friends: an ASP.NET Core server, a Tauri + SvelteKit desktop client for macOS and Windows, and a self-hosted LiveKit SFU for calls. See [README.md](README.md) for setup and [docs/reference/protocol.md](docs/reference/protocol.md) for the WebSocket gateway.

## Working agreements

- Decide structure and technology together: before adding a library, changing the repo layout, or choosing an auth, ID or storage approach, ask with a recommended option first. Take conventional defaults yourself and list them when you report back.
- Commit, push or open PRs only when asked. Branch from `main` as `feature/<name>`; commit messages use Conventional Commits (`feat:`, `fix:`, `chore:`).
- Docs follow Diátaxis: `docs/how-to/`, `docs/reference/`, `docs/explanation/`, one purpose per page, listed in [docs/README.md](docs/README.md). Update affected pages in the same change as the code; server settings are in [docs/reference/configuration.md](docs/reference/configuration.md). Describe only what exists.
- Don't change the user's local setup (`deploy/.env`) without asking.

## Commands

```bash
# Postgres + LiveKit (Docker / OrbStack)
docker compose -f deploy/compose.dev.yaml up -d

# Server (http://localhost:5080), from server/
dotnet run --project src/Hollow.Server
dotnet test
dotnet tool restore
dotnet ef migrations add <Name> --project src/Hollow.Server --output-dir Infrastructure/Data/Migrations

# Client, from client/
npm run tauri dev     # desktop app with hot reload
npm run check         # svelte-check + TypeScript, run before handing work back
npm run build
```

CI ([.github/workflows/ci.yml](.github/workflows/ci.yml)) builds and tests the server, fails on pending EF model changes, builds the Docker image, and runs `npm run check` and `npm run build`. Desktop bundles only build on manual dispatch.

## Server (`server/`)

- .NET 10, pinned by `global.json`. Warnings are errors and analyzers run at `latest-recommended`, so fix warnings instead of suppressing them.
- Only the .NET 10 SDK is installed. NuGet's "latest" is often 11.x: add packages with `--version "10.*"`, then pin the exact version.
- Configuration order: `appsettings.json` → `appsettings.{Environment}.json` → environment variables (`Section__Key`). The development connection string is in `appsettings.Development.json`; the project doesn't use user secrets. Machine-specific values such as a different Postgres port go in environment variables (`ConnectionStrings__Hollow`), never in committed files.
- In Development the server applies migrations at startup (`Database:MigrateOnStartup`). `dotnet ef` uses `DesignTimeDbContextFactory` with a fixed connection string, so it can create migrations without a database but `dotnet ef database update` will not reach a non-default database.
- `dotnet ef`: `-c` means `--context`. Write `--configuration Release` in full.
- One project, in layers: `Controllers/` → `Services/` → `Infrastructure/` (`Data`, `Storage`, `Gateway`, `Auth`, `Health`), with requests and DTOs in `Contracts/`. Infrastructure never uses services or controllers.
- Controllers only translate HTTP: they take the request, call one service and pick the status code. Rules, transactions and gateway events belong in the domain's service. Services are concrete classes registered in `ServiceSetup`, use `HollowDbContext` directly and know nothing about HTTP. Queries that are shared are extension methods in `Infrastructure/Data/Queries/`.
- Services report expected failures by throwing from `Services/Exceptions/` (`NotFoundException`, `ForbiddenException`, `ValidationException`, …). `ServiceExceptionFilter` turns them into responses, so a new exception type also needs a case there.
- Every entity ID is a UUIDv7 from `Ids.New()` (monotonic within the process). Sorting by ID sorts by creation time, and message pagination relies on it. Don't use `Guid.NewGuid()`.
- Postgres naming is snake_case via `EFCore.NamingConventions`.
- Each entity is mapped in its own `IEntityTypeConfiguration<T>` class in `Infrastructure/Data/Configurations/`, which `HollowDbContext` picks up automatically. Don't map entities in `OnModelCreating`.
- XML doc `<summary>` tags are never one-liners: the opening tag, the text and the closing tag each go on their own lines.
- Tests are xUnit with `WebApplicationFactory` (`HollowFactory`) against a real Postgres from Testcontainers (Docker must be running). Each test class gets its own database; `factory.CreateUserAsync()` registers a user and returns an authenticated client. Common API calls are extension methods on it in `TestApi`, gateway sockets are in `TestGateway`.
- Auth: `TokenService` issues JWT access tokens and rotating refresh tokens for a `User`, independent of how they signed in. Controllers get the caller with `User.GetUserId()` and pass the ID to the service. `Auth:SigningKey` is required outside Development.
- `JwtBearer` pulls in `Microsoft.Bcl.Cryptography` 10.0.2, which has an advisory; the server project pins a patched 10.0.x directly.
- Gateway frames are `{ "type", "data" }` JSON envelopes. Any HTTP API or gateway change also updates [docs/reference/protocol.md](docs/reference/protocol.md).
- Conversations a caller isn't a member of answer 404, not 403.
- `ConversationDto` is per member (`UnreadCount`, `IsMuted`, `IsHidden`). Push it with `gateway.SendConversationAsync`, which loads it for each recipient; never send one member's copy to others.
- Presence: `PresenceTracker` decides who is online and announces it to everyone on the server, with a delay before going offline. Use its `OnlineUserIds` for what users see; `ConnectionRegistry.IsOnline` only says whether a socket is open right now. In tests, `ReceiveAsync` and `ExpectAsync` skip `presence.updated`; use `ReceivePresenceAsync`.
- Profiles: `UserDto.Projection` is the one EF projection of a user (nested ones use `.Select(m => m.User).AsQueryable().Select(UserDto.Projection)`), and it leaves out expired custom statuses. Profile and status changes go to everyone as `user.updated`; `StatusExpiryJob` clears expired statuses. Pictures of users and groups are files under `avatars/` made by `AvatarImage` (square WebP) through `AvatarService`; each new picture has a new ID and the old file is deleted after the commit.
- Uploaded files go through `IFileStore` (`Infrastructure/Storage/`). Deleting messages leaves their attachment rows with `message_id` null; pass those IDs to `AttachmentCleaner` after the commit, which deletes files and rows.
- `ImageMetadata` copies only known image blocks. Anything new it should keep must be added to its lists.
- Calls: LiveKit's rooms are the source of truth. `CallRegistry` (in memory) mirrors them from webhooks and from `CallSyncJob`, and every change goes through `CallService`, which sends the `call.*` events. LiveKit's API, tokens and webhook signatures are in `Infrastructure/LiveKit/`, without an SDK. Tests use `FakeLiveKit`.
- Changes to a group's members or owner, and deleting messages, run in a transaction that starts with `db.LockConversationAsync`.
- `MessageDto.Projection` carries the message's `ReplyTo` (start of the answered message), `Reactions` and `Pin`; `ConversationDto.Projection` repeats it for `LastMessage`, so change both. Lists of messages come with their users from `db.UsersOfMessagesAsync`. Replies keep `reply_to_id` with `ON DELETE SET NULL`; reactions cascade with their message. `ReactionService` sends `reaction.added`/`reaction.removed` only when something changed.
- Pinned messages are `pinned_at`/`pinned_by_id` on `messages` (`PinService`, at most 50 per conversation, checked under `LockConversationAsync`). `SearchService` matches each word with `ILIKE '%word%'` on content and attachment file names, served by `pg_trgm` GIN indexes; escape LIKE wildcards in anything new that searches.
- Client → server gateway events are handled in `GatewayHandler.DispatchAsync`. `typing.start` goes to `TypingRelay`, which checks membership, throttles and passes it on; nothing about typing is stored.
- Custom emoji (`CustomEmojiService`) are written as `:name:` in messages and reactions; the text is never rewritten, so a deleted one shows as its name. `EmojiImage` makes still pictures a small WebP and keeps animated GIFs (metadata stripped) under a size limit. Sounds (`SoundService`) are WAV only: `WaveAudio` checks the length from the header and keeps only format and samples. `sound.play` goes to `SoundboardRelay`, which checks the user is in the call, throttles and passes it on to the other participants. Anyone can add or delete both; changes go to everyone.

## Client (`client/`)

- SvelteKit 3 with Svelte 5 runes, static adapter (no Node server inside Tauri). There is no `svelte.config.js`: Kit config lives in `sveltekit({...})` in `vite.config.js`.
- `$lib` is replaced by the `#lib` subpath import (package.json `imports`). Imports name the file with its extension: `import { settings } from "#lib/settings.svelte.ts"`.
- Shared reactive state lives in `*.svelte.ts` modules (see `gateway.svelte.ts`, `settings.svelte.ts`).
- Settings persist in the webview's `localStorage`. Each section of the settings screen is a route under `settings/`, sharing the layout's column and form styles. The refresh token goes to the OS credential store through the `secret_*` Tauri commands (`src-tauri/src/secrets.rs`, `keyring` crate); the access token stays in memory.
- Routes: `(auth)` holds the signed-out screens (server, login, register), `(app)` everything behind sign-in; the root layout redirects between them. Authenticated calls go through `session.api()`, which refreshes the token when needed.
- `chat.svelte.ts` holds conversations and messages and applies gateway events. Sending is optimistic and matched to the server's copy by nonce. Gateway events can arrive out of order or after the HTTP response for the same change, so handlers must tolerate both.
- After a reconnect, `ready` replaces all state, and `chat` reloads the open threads (`stale` marks ones that still need it). New state that the gateway pushes must also be restored from `ready`.
- `people.svelte.ts` holds everyone on the server and whom the user pinned, from `ready`, `user.created`, `user.updated` and `pin.updated`. Home (`/`) shows them with the running calls and unread conversations.
- `presence.svelte.ts` holds who is online; `presence.status(id)` is what to show (their availability, or null while offline). Pass it to `Avatar`'s `status`. Do not disturb (`session.user.availability`) silences notifications and ringing.
- Invite links: `https://<server>/invite/<code>` is a server page (`Controllers/Pages/InvitePage.html`) that opens `hollow://invite?server=…&code=…`. `inviteLinks.svelte.ts` receives those (`tauri-plugin-deep-link`; `tauri-plugin-single-instance` forwards them on Windows), and the root layout switches servers, asking first when signed in elsewhere, and opens the register form with the code.
- `Avatar.svelte` finds the picture itself from the ID (`people` for users, `chat` for groups) and falls back to the initial. `profile.ts` changes the signed-in user's profile and status; `user.updated` updates `people`, `chat` and `session.user`. Clicking a person opens their card with `profileCard.open(userId, event)`.
- `notifications.ts` shows desktop notifications through `tauri-plugin-notification`, only in Tauri and while the window isn't focused, and plays the message sound. A mention of the user notifies even in a muted conversation. Notifications are silent; all sounds (ringtone, messages, call joins and leaves) are synthesized in `sounds.ts` and play on the call speaker.
- Closing the window hides it (`lib.rs`); the tray (`src-tauri/src/tray.rs`) reopens it or quits. Anything that shows the window must call `show()` before focusing it. `tauri-plugin-autostart` starts the app with `--autostart`, which keeps the window hidden. `badge.ts` puts the unread count on the Dock icon, or a drawn overlay icon on Windows.
- `updates.svelte.ts` checks GitHub releases through `tauri-plugin-updater` (not in dev builds), downloads in the background and installs on the user's restart, never offered during a call. Releases come from `.github/workflows/release.yml` on a `v*` tag; the updater bundles and signatures are only made there (`createUpdaterArtifacts` is passed in the workflow, not set in `tauri.conf.json`).
- Mentions are plain `@username` text (usernames never change). `mentions.ts` finds them and resolves them through `people`; `markdown.ts` renders known ones as `.mention` spans when `renderMarkdown` gets `{ resolveMention }`.
- Replies and reactions: `replies.svelte.ts` holds what each conversation's composer answers; `chat.toggleReaction` is optimistic and the gateway events are idempotent; `chat.show` loads the thread around a message (`loadAround`) to jump to it.
- A thread can be a window that doesn't reach the newest message (`hasNewer`): `loadNewer` fills it towards the present, gateway messages wait in `#later` until it does, and sending or reopening the conversation returns to the newest (`loadLatest`). Loads that replace a thread carry a version so a late answer can't overwrite a newer one.
- Finding things: `find.svelte.ts` holds the panel beside a conversation (search, pins or images, `FindPanel.svelte`), the search and the `target` message that `MessageList` jumps to after `find.jump` navigates. `pins.svelte.ts` holds each conversation's pinned list and pins optimistically. Ctrl/⌘F opens the search. `gallery.svelte.ts` holds each conversation's images, paged by message ID and updated from `message.created`/`message.deleted`; `GalleryGrid.svelte` shows them and steps through them in `Lightbox`, whose previous/next and "Show in chat" are optional.
- Custom emoji: `customEmoji.svelte.ts` holds them from `ready` and `emoji.*` and fetches each picture once (`url()`); `EmojiGlyph.svelte` shows any emoji string, Unicode or `:name:`. `markdown.ts` renders known ones when `renderMarkdown` gets `{ resolveEmoji }`, and `EmojiPicker` offers them unless `custom={false}` (sound emoji, which the server only takes as Unicode).
- Soundboard: `soundboard.svelte.ts` holds the sounds and plays them locally on `sound.played` while in that call, at `settings.soundboardVolume`; nothing is mixed into the microphone. `soundFiles.ts` decodes what the user picks and uploads at most 5 s as mono 16-bit WAV. Settings → Emoji and Soundboard manage both.
- `typing.svelte.ts` sends `typing.start` while the text changes (at most every 3 s) and shows others for a few seconds after their last signal or until their message arrives.
- `EmojiPicker.svelte` gets its emoji from `emoji.svelte.ts`, which imports `emojibase-data` lazily (its own chunk) and keeps recently used emoji in `localStorage`. Messages of only one to three emoji show larger (`isOnlyEmoji`).
- Attachments: `uploads.svelte.ts` uploads picked files before sending, `media.ts` fetches images with the token and shows them as blob URLs, `downloads.svelte.ts` saves files through a signed link. The webview's download hook is in `src-tauri/src/downloads.rs`, which is why `lib.rs` creates the window instead of the config (`"create": false`).
- Calls: `calls.svelte.ts` holds the running and ringing calls of all conversations, `voice.svelte.ts` the one this client is in (LiveKit room, microphone, speakers). When LiveKit gives up reconnecting, `voice` rejoins with a new room, but only while the call is still running. `microphoneTest.ts` (Settings → Voice) opens the microphone outside calls and must release it when stopped, when the page is left and when a call starts. WebKit can't choose the output for calls, so the speaker choice only exists on Windows (`canChooseSpeaker`).
- Screen sharing: `screens.svelte.ts` holds the user's own share, whose screen is watched, and the pop-out. Rooms connect with `autoSubscribe: false`, and `screens` subscribes to the microphones and the watched screen, so any new kind of track must be added there. `getDisplayMedia` and `requestPictureInPicture` only work straight from a click: don't `await` anything before them.
- Message markdown is rendered by markdown-it with raw HTML off (`markdown.ts`). Links with `target="_blank"` open in the system browser through `tauri-plugin-opener`.
- On macOS, test microphone, camera, screen sharing and notifications with a bundled app (`npm run tauri build -- --bundles app`): `Info.plist` permissions don't apply to `tauri dev`, and notifications appear as Terminal's there.

## Visual style

- **Colors:** the neutral tones come from Authora's Branding, the accent is the logo's background `#07424a`. `--accent-fill` is that exact color, for filled buttons. `--accent` is for text, icons and outlines: in dark mode it is the same hue lightened until it reaches 7:1 contrast on `--surface`, giving `#62b1be`. The colors are in [client/src/lib/styles/appearances.css](client/src/lib/styles/appearances.css), and the mockup is the [design canvas](https://claude.ai/artifact/RUi8VPx45qZzHn9b7BGGKy).
- **Dark first.** `<html data-appearance="dark">` is the default, and a light set exists in the same file.
- **Use only the color role names** (`--bg`, `--surface`, `--surface-2`, `--hover`, `--text`, `--text-2`, `--line`, `--line-strong`, `--accent`, `--accent-soft`, `--on-accent`, `--accent-fill`, `--accent-fill-hover`, `--on-accent-fill`, `--ok`, `--warn`, `--bad`), never raw colors in components, so a color set changes in one place.
- **Avatars** show one initial on an `--avatar-*` (people) or `--avatar-group-*` (groups) color. A user's comes from the server (`avatarColor`, 1 to `AVATAR_COLORS`, which must match `AccountRules.AvatarColors`): registration gives the least used one and the user can choose another. Groups get theirs from the ID in `Avatar.svelte`. Always pass the ID of the user or group.
- `--accent` marks what you can act on and where you are. `--ok`, `--warn` and `--bad` only ever mean a state, such as online, away or failed.
- **Logo:** `client/static/logo.svg`. `favicon.svg` is the same ghost without folds, for 32px and smaller. The app icons in `client/src-tauri/icons/` are made from both, and `icon.icns` has the margin macOS expects.
- **Font:** Rubik (`@fontsource-variable/rubik`), bundled with the app and never loaded from a CDN. Weights 400, 500 and 600.
- **8px grid.** Use `--space-8` to `--space-64`; `--space-4` is only for tight inner gaps such as icon to label or badge padding. Body text is 16/24, small text 13/16, titles 20/32 and 24/32 (`--font-size-*` and `--line-height-*`). Buttons, inputs and list rows are `--control` (40px) tall, with `--radius-sm` (8px) corners on controls and `--radius` (16px) on cards.
- Messages are a flat log (avatar, name, text, grouped by sender), not bubbles.
