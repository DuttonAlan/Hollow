# Hollow

A small, self-hosted chat and voice app for a group of friends: invite-only accounts, 1:1 and group chats, screenshots and files, voice calls and screen sharing. One server you run yourself, a desktop client for macOS and Windows.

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
docs/     Protocol and design docs
```

## Running locally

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

This starts Postgres on `localhost:5432` and a LiveKit dev server on `ws://localhost:7880` (API key `devkey`, secret `secret`). If port 5432 is taken, set `POSTGRES_PORT` in `deploy/.env` (see the comment there).

### 2. Server

```bash
cd server
dotnet run --project src/Hollow.Server
```

The server listens on `http://localhost:5080` and applies database migrations on startup in Development.

- `GET /health`: is the process up
- `GET /health/ready`: can it reach the database
- `/auth`, `/users`, `/invites`, `/conversations`: HTTP API, and `/ws`: WebSocket gateway, see [docs/protocol.md](docs/protocol.md)

On a server without accounts, the log shows a bootstrap invite code:

```
warn: Hollow.Server.Invites.BootstrapInvite[…] No accounts yet. Register the first (admin) account with invite code K7QF-M2XA-9PRT
```

Register with it in the client to become the admin, then create invites for friends under **Settings → Invites**. Each code works once.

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

## Configuration

The server reads `appsettings.json`, then `appsettings.{Environment}.json`, then user secrets (Development only), then environment variables. Nested keys use `__` in environment variables:

| Setting | Environment variable | Default |
|---|---|---|
| Postgres connection string | `ConnectionStrings__Hollow` | Development: `localhost:5432`, db/user/password `hollow` |
| Apply migrations on startup | `Database__MigrateOnStartup` | `true` in Development, otherwise `false` |
| Access token signing key, at least 32 bytes. **Required** outside Development; generate one with `openssl rand -base64 48` | `Auth__SigningKey` | a fixed key in Development only |
| Access token lifetime | `Auth__AccessTokenMinutes` | `15` |
| Refresh token lifetime | `Auth__RefreshTokenDays` | `30` |
| Requests per minute and IP to `/auth/*` | `Auth__RateLimitPerMinute` | `30` |
| Allowed client origins (CORS) | `Cors__AllowedOrigins__0`, `__1`, … | Tauri origins (+ `localhost:1420` in Development) |
| Client heartbeat interval | `Gateway__HeartbeatIntervalSeconds` | `30` |

Logs are JSON on stdout, except in Development where they are single-line text.

## Database migrations

```bash
cd server
dotnet tool restore
dotnet ef migrations add <Name> --project src/Hollow.Server --output-dir Data/Migrations
```

All IDs are UUIDv7, so sorting by ID sorts by creation time.

## Testing a call between two machines

The client has a **Test call** view for trying LiveKit calls and screen sharing between machines.

1. On the Mac, start LiveKit so other machines can reach it:
   ```bash
   livekit-server --dev --bind 0.0.0.0
   ```
   or set `LIVEKIT_NODE_IP` in `deploy/.env` to the Mac's LAN IP and use the compose stack.
2. On both machines open **Test call**, set the LiveKit URL to `ws://<mac-ip>:7880`, use the same room name and a different identity, and press **Join**. Leaving *Token* empty signs a dev token with `devkey`/`secret`.

macOS notes: grant Screen Recording in System Settings for screen sharing, and test with a bundled app (`npm run tauri build -- --bundles app`), not `tauri dev`: the microphone and camera entries in `Info.plist` only apply to the bundled app.

## License

[AGPL-3.0](LICENSE). If you run a modified version of Hollow as a service, you have to publish your changes.
