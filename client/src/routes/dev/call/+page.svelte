<script lang="ts">
  // Temporary test-call view for M0 (#9: Windows ↔ macOS call). Replaced by the real call UI in M4.
  import { Room, RoomEvent, Track, type RemoteTrack } from "livekit-client";
  import { onDestroy } from "svelte";
  import { createDevToken } from "./devToken";

  let url = $state("ws://localhost:7880");
  let roomName = $state("test");
  let identity = $state(`user-${Math.random().toString(36).slice(2, 6)}`);
  let apiKey = $state("devkey");
  let apiSecret = $state("secret");
  let token = $state("");

  let status = $state("disconnected");
  let micOn = $state(false);
  let sharing = $state(false);
  let shareAudio = $state(false);
  let log = $state<string[]>([]);
  let media = $state<HTMLDivElement>();
  let room = $state<Room | null>(null);

  function say(msg: string) {
    log = [`${new Date().toLocaleTimeString()}  ${msg}`, ...log].slice(0, 200);
    console.log("[call]", msg);
  }

  function checkCapabilities() {
    say(`secure context: ${window.isSecureContext}`);
    say(`getUserMedia: ${typeof navigator.mediaDevices?.getUserMedia}`);
    say(`getDisplayMedia: ${typeof navigator.mediaDevices?.getDisplayMedia}`);
    say(`RTCPeerConnection: ${typeof RTCPeerConnection}`);
    say(`user agent: ${navigator.userAgent}`);
  }

  async function join() {
    const r = new Room({ adaptiveStream: true, dynacast: true });

    r.on(RoomEvent.TrackSubscribed, (track: RemoteTrack, _pub, participant) => {
      say(`receiving ${track.kind} (${track.source}) from ${participant.identity}`);
      const el = track.attach();
      if (track.kind === Track.Kind.Video) el.style.width = "100%";
      media?.appendChild(el);
    });
    r.on(RoomEvent.TrackUnsubscribed, (track) => track.detach().forEach((el) => el.remove()));
    r.on(RoomEvent.ParticipantConnected, (p) => say(`${p.identity} joined`));
    r.on(RoomEvent.ParticipantDisconnected, (p) => say(`${p.identity} left`));
    r.on(RoomEvent.ActiveSpeakersChanged, (speakers) => {
      if (speakers.length) say(`speaking: ${speakers.map((s) => s.identity).join(", ")}`);
    });
    r.on(RoomEvent.Disconnected, () => {
      status = "disconnected";
      say("disconnected");
      reset();
    });

    try {
      status = "connecting…";
      const jwt = token.trim() || (await createDevToken({ apiKey, apiSecret, room: roomName, identity }));
      await r.connect(url, jwt);
      room = r;
      status = `connected to "${r.name}" as ${r.localParticipant.identity}`;
      say(status);
      await toggleMic();
    } catch (e) {
      status = "error";
      say(`connect failed: ${e}`);
    }
  }

  async function toggleMic() {
    if (!room) return;
    try {
      await room.localParticipant.setMicrophoneEnabled(!micOn);
      micOn = !micOn;
      say(micOn ? "mic on" : "mic muted");
    } catch (e) {
      say(`mic failed: ${e}`);
    }
  }

  async function toggleShare() {
    if (!room) return;
    try {
      await room.localParticipant.setScreenShareEnabled(!sharing, { audio: shareAudio });
      sharing = !sharing;
      say(sharing ? "screen share started" : "screen share stopped");
    } catch (e) {
      say(`screen share failed: ${e}`);
    }
  }

  function reset() {
    room = null;
    micOn = false;
    sharing = false;
    if (media) media.innerHTML = "";
  }

  async function leave() {
    await room?.disconnect();
    reset();
  }

  onDestroy(() => void room?.disconnect());
</script>

<h1>Test call</h1>
<p class="hint">
  Temporary view for testing LiveKit calls. Leave <em>Token</em> empty to sign one here with the dev key/secret.
</p>

<fieldset disabled={!!room}>
  <label>LiveKit URL <input bind:value={url} /></label>
  <label>Room <input bind:value={roomName} /></label>
  <label>Identity <input bind:value={identity} /></label>
  <label>API key <input bind:value={apiKey} /></label>
  <label>API secret <input bind:value={apiSecret} type="password" /></label>
  <label>Token <input bind:value={token} placeholder="optional, overrides key/secret" /></label>
</fieldset>

<div class="row">
  <button onclick={checkCapabilities}>Check capabilities</button>
  <button class="primary" onclick={join} disabled={!!room}>Join</button>
  <button onclick={toggleMic} disabled={!room}>{micOn ? "Mute" : "Unmute"}</button>
  <button onclick={toggleShare} disabled={!room}>{sharing ? "Stop sharing" : "Share screen"}</button>
  <label class="check"><input type="checkbox" bind:checked={shareAudio} /> share system audio</label>
  <button onclick={leave} disabled={!room}>Leave</button>
</div>

<p class="status"><strong>Status:</strong> {status}</p>

<div class="grid">
  <div class="media" bind:this={media}></div>
  <pre class="log">{log.join("\n")}</pre>
</div>

<style>
  h1 {
    margin-bottom: var(--space-8);
    font-size: var(--font-size-xl);
    line-height: var(--line-height-xl);
  }
  .hint {
    margin-bottom: var(--space-24);
    color: var(--text-2);
  }
  fieldset {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(224px, 1fr));
    gap: var(--space-16);
    border: none;
    padding: 0;
    margin: 0 0 var(--space-16);
  }
  fieldset label {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }
  .row {
    display: flex;
    gap: var(--space-8);
    flex-wrap: wrap;
    align-items: center;
  }
  .check {
    display: flex;
    gap: var(--space-8);
    align-items: center;
  }
  .status {
    margin-top: var(--space-16);
  }
  .grid {
    display: grid;
    grid-template-columns: 2fr 1fr;
    gap: var(--space-16);
    margin-top: var(--space-16);
  }
  .media {
    background: #000;
    min-height: 240px;
    border-radius: var(--radius);
    overflow: hidden;
  }
  .log {
    background: var(--surface-2);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    padding: var(--space-8);
    max-height: 420px;
    overflow: auto;
    font-size: 12px;
    line-height: var(--line-height-sm);
    margin: 0;
  }
</style>
