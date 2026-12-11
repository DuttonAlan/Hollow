# Test a call between two machines

You can call between two machines on the same network, and the client's **Test call** view joins a LiveKit room directly to try screen sharing. The steps call the machine that runs the servers the *host*.

## 1. Start the servers on the host

1. Set the host's LAN IP in `deploy/.env`, so LiveKit tells clients to send media there:

   ```bash
   LIVEKIT_NODE_IP=192.168.1.20
   ```

2. Start Postgres, LiveKit and the server:

   ```bash
   docker compose -f deploy/compose.dev.yaml --profile server up -d
   ```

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

## 4. Try screen sharing

On both machines:

1. Sign in as above. You can use the same account on both.
2. Open **Settings** and follow **Test call** under **Developer**.
3. Set **LiveKit URL** to `ws://<host-ip>:7880`.
4. Use the same **Room** and a different **Identity** on each machine.
5. Leave **Token** empty. The view signs one with the development key `devkey` and secret `secret`.
6. Press **Join**, then try **Unmute** and **Share screen**.
