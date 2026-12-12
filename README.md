<img src="client/static/logo.svg" alt="Hollow logo" width="96" height="96">

# Hollow

A small, self-hosted chat and voice app for a group of friends: invite-only accounts with profile pictures and statuses, 1:1 and group chats, screenshots and files, the group's own emoji, voice calls with a soundboard, and screen sharing. One server you run yourself, a desktop client for macOS and Windows.

## Stack

| Part | Tech |
|---|---|
| Server | ASP.NET Core (.NET 10), EF Core + PostgreSQL, raw WebSockets |
| Client | Tauri 2, SvelteKit 3, Svelte 5, TypeScript |
| Calls | LiveKit (self-hosted SFU) via the LiveKit JS SDK |

## Repository layout

```
server/   ASP.NET Core server (Hollow.slnx, src/Hollow.Server, tests/Hollow.Server.Tests)
client/   Tauri + SvelteKit desktop client
deploy/   Docker Compose and deployment files
docs/     How-to guides, reference and explanation
```

## Quick start

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (LTS) and npm
- [Rust](https://rustup.rs/) and the [Tauri prerequisites](https://v2.tauri.app/start/prerequisites/) for your OS
- Docker

### 1. Postgres and LiveKit

```bash
cp deploy/.env.example deploy/.env
docker compose -f deploy/compose.dev.yaml up -d
```

This starts Postgres on `localhost:5432` and a LiveKit dev server on `ws://localhost:7880` (API key `devkey`, secret `secret`). If port 5432 is taken, [use a different port](docs/how-to/use-a-different-postgres-port.md).

### 2. Server

```bash
cd server
dotnet run --project src/Hollow.Server
```

The server listens on `http://localhost:5080` and applies database migrations on startup in Development.

- `GET /health`: is the process up
- `GET /health/ready`: can it reach the database
- `/auth`, `/users`, `/invites`, `/conversations`, `/messages`, `/attachments`: HTTP API, `/livekit/webhook`: webhooks from LiveKit, and `/ws`: WebSocket gateway, see the [protocol reference](docs/reference/protocol.md)

On a server without accounts, the log shows a bootstrap invite code:

```
warn: Hollow.Server.Services.Background.BootstrapInvite[…] No accounts yet. Register the first (admin) account with invite code K7QF-M2XA-9PRT
```

Register with it in the client to become the admin, then create invites for friends under **Settings → Invites**, which copies a link to send them. The link opens Hollow with the server and code filled in, or offers the download. Each invite works once.

Uploaded files are stored in `server/src/Hollow.Server/storage/`, see [`Attachments:Path`](docs/reference/configuration.md#attachments).

To run the server in Docker instead, add `--profile server` to the compose command in step 1.

### 3. Client

```bash
cd client
npm install
npm run tauri dev
```

On first start the client asks for the server address (`http://localhost:5080` locally), then for a login or an invite code. The refresh token is kept in the macOS Keychain or the Windows Credential Manager, so the app stays signed in across restarts. Opened with plain `npm run dev` in a browser, there is no credential store and the session lasts for the tab.

### Tests

```bash
cd server && dotnet test
cd client && npm run check
```

Server tests run against a real Postgres that [Testcontainers](https://dotnet.testcontainers.org/) starts in Docker, so Docker (or OrbStack) must be running.

## Documentation

The documentation is in [docs/](docs/README.md):

- **How-to guides**: [use a different Postgres port](docs/how-to/use-a-different-postgres-port.md), [add a database migration](docs/how-to/add-a-database-migration.md), [test a call between two machines](docs/how-to/test-a-call-between-two-machines.md), [release a new version](docs/how-to/release-a-new-version.md)
- **Reference**: [protocol](docs/reference/protocol.md), [configuration](docs/reference/configuration.md)
- **Explanation**: [sessions and tokens](docs/explanation/sessions-and-tokens.md), [time-ordered IDs](docs/explanation/time-ordered-ids.md), [files and images](docs/explanation/files-and-images.md), [connection, presence and notifications](docs/explanation/connection-and-presence.md), [voice calls](docs/explanation/voice-calls.md), [screen sharing](docs/explanation/screen-sharing.md), [custom emoji and the soundboard](docs/explanation/custom-emoji-and-soundboard.md), [the desktop app](docs/explanation/desktop-app.md)

## License

[AGPL-3.0](LICENSE). If you run a modified version of Hollow as a service, you have to publish your changes.
