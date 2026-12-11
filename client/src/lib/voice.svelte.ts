// The call this client is in: the connection to its LiveKit room, the microphone, and who is speaking or muted. Plays a
// sound when someone joins or leaves it.
import {
  ConnectionState,
  DisconnectReason,
  Room,
  RoomEvent,
  Track,
  type Participant,
  type RemoteTrack,
} from "livekit-client";
import { ApiError, errorMessage } from "#lib/api.ts";
import { canChooseSpeaker, findAudioDevice, type AudioDeviceKind } from "#lib/audioDevices.ts";
import { calls } from "#lib/calls.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { screens } from "#lib/screens.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import { saveSettings, settings, type AudioDevice } from "#lib/settings.svelte.ts";
import { playJoinedSound, playLeftSound } from "#lib/sounds.ts";
import type { CallParticipantData, CallToken } from "#lib/types.ts";

export type VoiceStatus = "idle" | "connecting" | "connected" | "reconnecting";

export interface VoiceParticipant {
  userId: string;
  speaking: boolean;
  muted: boolean;
}

const LATENCY_INTERVAL_MS = 5_000;

/** How long to try to get back into a call after LiveKit's own reconnecting gave up. */
const REJOIN_TIMEOUT_MS = 60_000;
const REJOIN_DELAYS_MS = [500, 2_000, 5_000];

class Voice {
  status: VoiceStatus = $state("idle");
  /** Null when not in a call. */
  conversationId: string | null = $state(null);
  /** The signed-in user comes last. */
  participants: VoiceParticipant[] = $state([]);
  muted = $state(false);
  /** Why others can't hear the user, or why a device couldn't be used. */
  deviceError: string | null = $state(null);
  /** Why the last call couldn't be joined or was interrupted. */
  failure: { conversationId: string; message: string } | null = $state(null);
  /** Round-trip time to LiveKit in ms. */
  latencyMs: number | null = $state(null);
  /** Whether the conversation shows the call or only the bar that opens it. */
  expanded = $state(true);

  #room: Room | null = null;
  /** Goes up with every join and leave, so a join that was overtaken stops. */
  #attempt = 0;
  #applyingMicrophone = false;
  #latencyTimer: ReturnType<typeof setInterval> | undefined;

  constructor() {
    gateway.on<CallParticipantData>("call.participant_joined", (data) => this.#onParticipantChanged(data, playJoinedSound));
    gateway.on<CallParticipantData>("call.participant_left", (data) => this.#onParticipantChanged(data, playLeftSound));
  }

  /** Joins the conversation's call, or starts it if there is none. Leaves the current call first. */
  async join(conversationId: string) {
    this.expanded = true;
    if (this.conversationId === conversationId) return;
    this.leave();
    calls.stopRinging(conversationId);

    const attempt = this.#attempt;
    this.conversationId = conversationId;
    this.status = "connecting";
    this.failure = null;

    try {
      await this.#connect(conversationId, attempt);
    } catch (e) {
      if (attempt === this.#attempt) this.#fail(`Couldn't join the call: ${errorMessage(e)}`);
    }
  }

  /** Throws if the call can't be joined. Stops quietly once another join or a leave has overtaken this one. */
  async #connect(conversationId: string, attempt: number) {
    const { url, token } = await session.api<CallToken>(`/conversations/${conversationId}/call/token`, { method: "POST" });
    const microphone = await findAudioDevice("audioinput", settings.microphone);
    const speaker = canChooseSpeaker ? await findAudioDevice("audiooutput", settings.speaker) : undefined;
    if (attempt !== this.#attempt) return;

    const room = new Room({
      audioCaptureDefaults: {
        ...(microphone ? { deviceId: microphone } : {}),
        noiseSuppression: settings.noiseSuppression,
      },
      audioOutput: speaker ? { deviceId: speaker } : undefined,
      // Screens are sent and received no larger than they are shown, and not at all while nobody watches.
      adaptiveStream: { pixelDensity: "screen" },
      dynacast: true,
    });
    this.#room = room;
    this.#listen(room);
    // `screens` subscribes to the microphones and to the screen being watched.
    await room.connect(url, token, { autoSubscribe: false });
    if (attempt !== this.#attempt) return;
    if (room.state === ConnectionState.Disconnected) throw new Error("The connection was lost.");
    // Registered only now, as errors while connecting are thrown.
    room.on(RoomEvent.Disconnected, (reason) => {
      if (room === this.#room) this.#onDisconnected(reason);
    });

    this.status = "connected";
    this.#refresh(room);
    this.#latencyTimer = setInterval(() => (this.latencyMs = room.engine.client.rtt || null), LATENCY_INTERVAL_MS);
    await this.#applyMicrophone(room);
    // Device names may only be known now that the microphone is in use.
    if (!microphone && settings.microphone) await this.#applyDevice("audioinput", settings.microphone);
    if (!speaker && settings.speaker) await this.#applyDevice("audiooutput", settings.speaker);
  }

  #onDisconnected(reason?: DisconnectReason) {
    switch (reason) {
      case DisconnectReason.DUPLICATE_IDENTITY:
        return this.#fail("You joined this call on another device.");
      case DisconnectReason.PARTICIPANT_REMOVED:
        return this.#fail("You were removed from the call.");
      default:
        void this.#rejoin();
    }
  }

  /** Joins the call again with a new connection, after the old one was lost for good. Keeps the microphone muted if it was. */
  async #rejoin() {
    const conversationId = this.conversationId;
    if (!conversationId) return;
    const attempt = ++this.#attempt;
    const wasSharing = screens.sharing;
    const giveUpAt = Date.now() + REJOIN_TIMEOUT_MS;
    this.status = "reconnecting";
    this.#dropRoom();

    for (let i = 0; ; i++) {
      await sleep(REJOIN_DELAYS_MS[Math.min(i, REJOIN_DELAYS_MS.length - 1)]);
      if (attempt !== this.#attempt) return;
      // Joining now would start a new call and ring for everyone.
      if (gateway.status === "connected" && !calls.get(conversationId)) {
        return this.#fail("The call ended while you were disconnected.");
      }
      try {
        await this.#connect(conversationId, attempt);
        // Capturing a screen again needs a click.
        if (wasSharing && attempt === this.#attempt) screens.error = "The connection was lost, so you no longer share your screen.";
        return;
      } catch (e) {
        if (attempt !== this.#attempt) return;
        console.warn("[voice] could not rejoin", e);
        this.#dropRoom();
        // No longer a member, or signed out.
        const refused = e instanceof ApiError && e.status < 500 && e.status !== 429;
        if (refused || Date.now() > giveUpAt) return this.#fail("The connection to the call was lost.");
      }
    }
  }

  #dropRoom() {
    const room = this.#room;
    this.#room = null;
    screens.reset();
    clearInterval(this.#latencyTimer);
    this.latencyMs = null;
    void room?.disconnect();
  }

  #onParticipantChanged({ userId, call }: CallParticipantData, play: () => void) {
    if (!settings.callSounds || this.status !== "connected" || call.conversationId !== this.conversationId) return;
    if (userId !== session.user?.id) play();
  }

  leave() {
    this.#attempt++;
    this.#dropRoom();
    this.status = "idle";
    this.conversationId = null;
    this.participants = [];
    this.muted = false;
    this.deviceError = null;
  }

  toggleMute() {
    if (!this.conversationId) return;
    this.muted = !this.muted;
    // While joining, this happens once connected.
    const state = this.#room?.state;
    if (this.#room && state !== ConnectionState.Connecting && state !== ConnectionState.Disconnected) {
      void this.#applyMicrophone(this.#room);
    }
  }

  /** Saves the choice and switches at once when in a call. Null follows the system's default. */
  async chooseDevice(kind: AudioDeviceKind, device: AudioDevice | null) {
    saveSettings(kind === "audioinput" ? { microphone: device } : { speaker: device });
    await this.#applyDevice(kind, device);
  }

  /** Saves the choice and applies it at once when in a call. */
  async setNoiseSuppression(on: boolean) {
    saveSettings({ noiseSuppression: on });
    const room = this.#room;
    if (!room) return;
    // For when the microphone starts again, e.g. after switching devices.
    room.options.audioCaptureDefaults = { ...room.options.audioCaptureDefaults, noiseSuppression: on };
    try {
      await room.localParticipant.getTrackPublication(Track.Source.Microphone)?.audioTrack?.applyConstraints({
        noiseSuppression: on,
      });
    } catch (e) {
      console.warn("[voice] could not change noise suppression", e);
    }
  }

  /** Makes the microphone match `muted`, including when that changes while the microphone is being switched. */
  async #applyMicrophone(room: Room) {
    if (this.#applyingMicrophone) return;
    this.#applyingMicrophone = true;
    try {
      let muted: boolean;
      do {
        muted = this.muted;
        await room.localParticipant.setMicrophoneEnabled(!muted);
        if (room !== this.#room) return;
        this.deviceError = null;
      } while (muted !== this.muted);
    } catch (e) {
      if (room !== this.#room) return;
      console.warn("[voice] microphone failed", e);
      this.muted = true;
      this.deviceError =
        e instanceof DOMException && e.name === "NotAllowedError"
          ? "Hollow isn't allowed to use your microphone. Others can't hear you."
          : "Your microphone can't be used. Others can't hear you.";
    } finally {
      this.#applyingMicrophone = false;
      // The next call was joined while this one's microphone was still starting.
      if (this.#room && this.#room !== room && this.status === "connected") void this.#applyMicrophone(this.#room);
      else if (room === this.#room) this.#refresh(room);
    }
  }

  async #applyDevice(kind: AudioDeviceKind, device: AudioDevice | null) {
    const room = this.#room;
    if (!room || (kind === "audiooutput" && !canChooseSpeaker)) return;
    const id = await findAudioDevice(kind, device);
    if (room !== this.#room || (device && !id)) return;
    try {
      // "default" is no device ID in WebKit, so it is only a preference there and falls back to the default.
      await room.switchActiveDevice(kind, id ?? "default", !!id);
      if (room === this.#room && !this.muted) this.deviceError = null;
    } catch (e) {
      console.warn("[voice] could not switch device", e);
      if (room === this.#room) {
        this.deviceError = `Couldn't switch to ${device?.label ?? "the system's default"}.`;
      }
    }
  }

  #listen(room: Room) {
    const refresh = () => this.#refresh(room);
    for (const event of [
      RoomEvent.ParticipantConnected,
      RoomEvent.ParticipantDisconnected,
      RoomEvent.ActiveSpeakersChanged,
      RoomEvent.TrackPublished,
      RoomEvent.TrackUnpublished,
      RoomEvent.TrackSubscribed,
      RoomEvent.TrackUnsubscribed,
      RoomEvent.TrackMuted,
      RoomEvent.TrackUnmuted,
      RoomEvent.LocalTrackPublished,
      RoomEvent.LocalTrackUnpublished,
    ] as const) {
      room.on(event, refresh);
    }

    // LiveKit has already detached a track when it reports that it is gone, so its element is remembered here.
    const players = new Map<RemoteTrack, HTMLMediaElement>();
    room.on(RoomEvent.TrackSubscribed, (track: RemoteTrack) => {
      if (track.kind !== Track.Kind.Audio) return;
      const player = track.attach();
      players.set(track, player);
      document.body.append(player);
    });
    room.on(RoomEvent.TrackUnsubscribed, (track: RemoteTrack) => {
      players.get(track)?.remove();
      players.delete(track);
    });

    room.on(RoomEvent.Reconnecting, () => {
      if (room === this.#room) this.status = "reconnecting";
    });
    room.on(RoomEvent.Reconnected, () => {
      if (room !== this.#room) return;
      this.status = "connected";
      this.#refresh(room);
    });
  }

  #refresh(room: Room) {
    if (room !== this.#room) return;
    const all: Participant[] = [...room.remoteParticipants.values(), room.localParticipant];
    this.participants = all.map((p) => ({
      userId: p.identity,
      speaking: p.isSpeaking && p.isMicrophoneEnabled,
      muted: !p.isMicrophoneEnabled,
    }));
    // Before LiveKit reports that it reconnects, it removes all participants. Waiting for the end of that keeps the
    // watched screen.
    queueMicrotask(() => {
      if (room === this.#room) screens.update(room);
    });
  }

  #fail(message: string) {
    const conversationId = this.conversationId;
    this.leave();
    if (conversationId) this.failure = { conversationId, message };
  }
}

const sleep = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

export const voice = new Voice();
