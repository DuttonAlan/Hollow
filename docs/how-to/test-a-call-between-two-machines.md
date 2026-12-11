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

## 5. If others can't hear you

First rule out the microphone, then the connection.

1. End the call and open **Settings → Voice**. Pick the microphone and press **Test microphone**. The bar should move while you speak; turn on **Hear yourself** with headphones to listen to it. If the bar stays still, choose another microphone, or on macOS allow Hollow under **System Settings → Privacy & Security → Microphone**.
2. On Windows, pick the speakers and press **Play test sound**. On macOS, calls play on the output chosen in the system's sound settings.
3. Call again. If the call stays at connecting or keeps reconnecting, check `LIVEKIT_NODE_IP` and the firewall from step 1: the media goes to the host directly, not through the server.
