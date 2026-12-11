# Test a call between two machines

You can call and share screens between two machines on the same network. The steps call the machine that runs the servers the *host*.

## 1. Start the servers on the host

1. Set the host's LAN IP in `deploy/.env`, so LiveKit tells clients to send media there:

   ```bash
   LIVEKIT_NODE_IP=192.168.1.20
   ```

2. Start Postgres, LiveKit and the server:

   ```bash
   docker compose -f deploy/compose.dev.yaml --profile server up -d --build
   ```

   `--build` matters: without it, Docker keeps using the server image from an earlier build.

   The server runs in Docker here because `dotnet run` only listens on `localhost`, and the view is behind sign-in, so the other machine needs to reach it.

If the host has a firewall, allow TCP 5080, 7880 and 7881 and UDP 7882.

## 2. Prepare macOS clients

Use a bundled app, not `tauri dev`. The microphone and camera entries in `Info.plist` only apply to the bundle:

```bash
cd client
npm run tauri build -- --bundles app
```

For screen sharing, allow Hollow under **System Settings → Privacy & Security → Screen Recording**.

## 3. Call

1. On both machines, sign in with the server address `http://<host-ip>:5080`, with a different account on each.
2. Open the conversation between the two accounts and press **Start call** on one machine.
3. Press **Accept** on the other.

## 4. Share a screen

1. In the call, press **Share your screen** on one machine and choose a quality. On Windows you can also turn on **Share system audio**.
2. Press **Choose screen or window** and pick one in the system's dialog. For system audio, also turn it on there.
3. The screen opens on the other machine. Point at it for **Fullscreen** and **Open in its own window**.

## 5. If a call doesn't connect

The **Test call** view joins a LiveKit room without Hollow's calls, which shows whether LiveKit or Hollow is the problem. On both machines:

1. Open **Settings** and follow **Test call** under **Developer**.
2. Set **LiveKit URL** to `ws://<host-ip>:7880`.
3. Use the same **Room** and a different **Identity** on each machine.
4. Leave **Token** empty. The view signs one with the development key `devkey` and secret `secret`.
5. Press **Join**, then try **Unmute** and **Share screen**.
