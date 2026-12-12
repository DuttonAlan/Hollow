# Configuration

## Server

The server reads these sources in order; later ones override earlier ones:

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. Environment variables

In environment variables, `__` separates nested keys: `Auth:SigningKey` becomes `Auth__SigningKey`. List entries are numbered: `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`.

### Database

| Setting | Default | Description |
|---|---|---|
| `ConnectionStrings:Hollow` | Development: `localhost:5432`, database, user and password `hollow`. Otherwise empty | Postgres connection string |
| `Database:MigrateOnStartup` | `true` in Development, otherwise `false` | Apply pending migrations when the server starts |

### Authentication

| Setting | Default | Description |
|---|---|---|
| `Auth:SigningKey` | A fixed key in Development, otherwise empty | Key that signs access tokens, at least 32 bytes. **Required** outside Development: the server doesn't start without it. Generate one with `openssl rand -base64 48` |
| `Auth:Issuer` | `hollow` | Issuer and audience of access tokens |
| `Auth:AccessTokenMinutes` | `15` | Access token lifetime |
| `Auth:RefreshTokenDays` | `30` | Refresh token lifetime |
| `Auth:RefreshRetrySeconds` | `300` | How long a used refresh token works again if its successor is unused. `0` turns this off |
| `Auth:RateLimitPerMinute` | `30` | Requests per minute and client IP to `/auth/*` |

### Invites

| Setting | Default | Description |
|---|---|---|
| `Invites:DownloadUrl` | `https://github.com/DuttonAlan/Hollow/releases/latest` | Where the [invite link page](protocol.md#invite-links) sends people who don't have Hollow yet. An `http://` or `https://` address |

### Attachments

| Setting | Default | Description |
|---|---|---|
| `Attachments:Path` | `storage`; in the Docker image `/data` | Folder for uploaded files. Relative paths start at the server's content root. The server creates it and must be able to write to it |
| `Attachments:MaxFileBytes` | `26214400` (25 MB) | Largest accepted file; sent to clients in `ready`. A reverse proxy in front of the server needs to allow requests slightly larger than this |
| `Attachments:UnsentLifetimeHours` | `24` | Uploads that no message uses are deleted after this time |

The folder belongs to the database: back up and restore both together. Download links are signed with a key derived from `Auth:SigningKey`.

### LiveKit

| Setting | Default | Description |
|---|---|---|
| `LiveKit:Url` | Development: `ws://localhost:7880`, otherwise empty | `ws://` or `wss://` address that clients connect to. **Required** |
| `LiveKit:ApiUrl` | Empty: the same address as `LiveKit:Url` | `http://` or `https://` address the server reaches LiveKit at, if it differs |
| `LiveKit:ApiKey` | Development: `devkey`, otherwise empty | LiveKit API key. **Required** |
| `LiveKit:ApiSecret` | Development: `secret`, otherwise empty | Secret of that key. **Required** |
| `LiveKit:SyncIntervalSeconds` | `60` | How often the server compares running calls with LiveKit's rooms |

The server doesn't start without the required settings. LiveKit must send its webhooks to `/livekit/webhook` on the server, signed with the same key:

```yaml
webhook:
  api_key: <LiveKit:ApiKey>
  urls:
    - https://<server>/livekit/webhook
```

### Gateway

| Setting | Default | Description |
|---|---|---|
| `Gateway:HeartbeatIntervalSeconds` | `30` | How often clients send `ping`; sent to them in `hello` |
| `Gateway:KeepAliveIntervalSeconds` | `20` | Interval of WebSocket ping frames from the server |
| `Gateway:KeepAliveTimeoutSeconds` | `20` | Time to wait for a pong frame before closing the connection |
| `Gateway:OfflineDelaySeconds` | `10` | How long a user still counts as online after their last connection closed |
| `Gateway:MaxMessageBytes` | `65536` | Largest accepted incoming frame |

### CORS

| Setting | Default | Description |
|---|---|---|
| `Cors:AllowedOrigins` | `tauri://localhost`, `http://tauri.localhost`, `https://tauri.localhost`; in Development also `http://localhost:1420` and `http://127.0.0.1:1420` | Origins that clients may call the server from |

### Logging

Logs go to stdout as JSON, or as single-line text in Development. Levels are set under `Logging:LogLevel`.

## Development stack

The server container (`--profile server`) keeps uploaded files in the `server-data` volume. `deploy/compose.dev.yaml` reads these from `deploy/.env`:

| Variable | Default | Description |
|---|---|---|
| `POSTGRES_PASSWORD` | `hollow` | Password of the `hollow` database user, applied when the database volume is first created |
| `POSTGRES_PORT` | `5432` | Port of Postgres on the host |
| `LIVEKIT_VERSION` | `v1.13.11` | LiveKit server image tag |
| `LIVEKIT_NODE_IP` | `127.0.0.1` | Address LiveKit tells clients to send media to. The server container also gives it to clients as LiveKit's address |

LiveKit sends its webhooks to port 5080 on the host, which reaches the server whether it runs with `dotnet run` or in its container.

| Port | Service |
|---|---|
| `POSTGRES_PORT` | Postgres |
| 7880 TCP | LiveKit signaling |
| 7881 TCP | LiveKit media over TCP |
| 7882 UDP | LiveKit media over UDP |
| 5080 TCP | Server, only with `--profile server` |
