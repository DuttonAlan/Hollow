// Shared screens in the call this client is in: sharing the user's own, and choosing whose to watch.
import {
  AudioPresets,
  ConnectionState,
  Track,
  VideoPreset,
  type RemoteParticipant,
  type RemoteTrackPublication,
  type RemoteVideoTrack,
  type Room,
} from "livekit-client";
import { errorMessage } from "#lib/api.ts";
import { settings, type ShareQuality } from "#lib/settings.svelte.ts";

/** Upper limits: smaller screens keep their size, and bitrates drop with the connection. */
const PRESETS: Record<ShareQuality, VideoPreset> = {
  "720p30": new VideoPreset(1280, 720, 2_500_000, 30, "medium"),
  "1080p30": new VideoPreset(1920, 1080, 5_000_000, 30, "medium"),
  "1080p60": new VideoPreset(1920, 1080, 8_000_000, 60, "medium"),
};

/** Options that TypeScript's DOM types don't have. */
interface DisplayMediaOptions extends DisplayMediaStreamOptions {
  systemAudio?: "include" | "exclude";
  windowAudio?: "system" | "window" | "exclude";
}

interface ScreenAudioConstraints extends MediaTrackConstraints {
  restrictOwnAudio?: boolean;
}

export const canShareScreen = typeof navigator.mediaDevices?.getDisplayMedia === "function";

/**
 * Only on Windows: WebKit (macOS) can't capture the system's audio. The webview must also be able to leave out what
 * Hollow plays, or everyone in the call would hear themselves.
 */
export const canShareAudio =
  canShareScreen &&
  /windows/i.test(navigator.userAgent) &&
  "restrictOwnAudio" in navigator.mediaDevices.getSupportedConstraints();

class Screens {
  /** Others in the call who share their screen, in the order they joined. */
  sharerIds: string[] = $state([]);
  /** Whose screen is shown. */
  watchingId: string | null = $state(null);
  /** The watched screen, or null until it arrives. */
  track: RemoteVideoTrack | null = $state.raw(null);
  /** Whether the watched screen is in its own floating window. */
  poppedOut = $state(false);
  /** Whether the user shares their own screen. */
  sharing = $state(false);
  /** The system asks what to share, or the share is being published. */
  starting = $state(false);
  error: string | null = $state(null);

  #room: Room | null = null;
  #stream: MediaStream | null = null;
  /** Goes up whenever a share starts or stops, so a start that was overtaken cleans up after itself. */
  #attempt = 0;
  #popoutVideo: HTMLVideoElement | null = null;

  /** Applies who is in the call and what they share. The first share to appear opens if none is watched. */
  update(room: Room) {
    // While reconnecting, participants are missing that come back.
    if (room.state !== ConnectionState.Connected) return;
    this.#room = room;

    const previous = this.sharerIds;
    const remotes = [...room.remoteParticipants.values()];
    this.sharerIds = remotes.filter((p) => p.getTrackPublication(Track.Source.ScreenShare)).map((p) => p.identity);
    if (this.watchingId && !this.sharerIds.includes(this.watchingId)) this.watchingId = null;
    this.watchingId ??= this.sharerIds.find((id) => !previous.includes(id)) ?? null;

    this.#subscribe(remotes);
  }

  /** Shows this user's screen instead of the current one. Null stops watching. */
  watch(userId: string | null) {
    this.watchingId = userId;
    if (this.#room) this.#subscribe([...this.#room.remoteParticipants.values()]);
  }

  /** Must be called from a click, or the webview refuses to ask what to share. */
  async start() {
    const room = this.#room;
    if (!room || this.sharing || this.starting) return;
    const attempt = ++this.#attempt;
    this.starting = true;
    this.error = null;

    let stream: MediaStream | undefined;
    try {
      const quality = settings.shareQuality;
      stream = await capture(PRESETS[quality], canShareAudio && settings.shareAudio);
      if (attempt !== this.#attempt) return stopTracks(stream);

      this.#stream = stream;
      const [video] = stream.getVideoTracks();
      const [audio] = stream.getAudioTracks();
      // The system's own "stop sharing", or the shared window was closed.
      video.addEventListener("ended", () => {
        if (attempt === this.#attempt) this.stop();
      });

      const smooth = quality === "1080p60";
      video.contentHint = smooth ? "motion" : "detail";
      await room.localParticipant.publishTrack(video, {
        source: Track.Source.ScreenShare,
        screenShareEncoding: PRESETS[quality].encoding,
        degradationPreference: smooth ? "maintain-framerate" : "maintain-resolution",
      });
      if (audio && attempt === this.#attempt) {
        await room.localParticipant.publishTrack(audio, {
          source: Track.Source.ScreenShareAudio,
          audioPreset: AudioPresets.musicHighQualityStereo,
          forceStereo: true,
          dtx: false,
          red: false,
        });
      }

      if (attempt === this.#attempt) this.sharing = true;
      else void unpublish(room, stream);
    } catch (e) {
      if (stream) void unpublish(room, stream);
      if (attempt !== this.#attempt) return;
      this.#stream = null;
      // Also thrown when the user closes the system's dialog without choosing anything.
      if (e instanceof DOMException && e.name === "NotAllowedError") return;
      console.warn("[screens] could not share", e);
      this.error = `Couldn't share your screen: ${errorMessage(e)}`;
    } finally {
      if (attempt === this.#attempt) this.starting = false;
    }
  }

  stop() {
    const stream = this.#endShare();
    if (stream && this.#room) void unpublish(this.#room, stream);
  }

  /** The call is over, and its connection with it, so there is nothing to unpublish. */
  reset() {
    this.#endShare();
    this.#room = null;
    this.sharerIds = [];
    this.watchingId = null;
    this.#show(null);
    this.error = null;
  }

  /**
   * Moves the watched screen to a floating window, which stays open in other conversations. Must be called straight
   * from a click, or the webview refuses.
   */
  async popOut() {
    const video = this.#popoutVideo;
    const track = this.track;
    if (!video || !track) return;
    this.error = null;
    try {
      await video.requestPictureInPicture();
      // WebKit pauses the video whenever the floating window closes.
      void video.play().catch(() => {});
      if (this.track !== track) return void this.closePopout();
      this.poppedOut = true;
      // LiveKit sends the size of the elements it knows, so this one counts as large while it is in use.
      Object.assign(video.style, { width: "100vw", height: "100vh" });
      track.attach(video);
    } catch (e) {
      console.warn("[screens] could not pop out", e);
      this.error = "Couldn't open the screen in its own window.";
    }
  }

  async closePopout() {
    if (document.pictureInPictureElement) await document.exitPictureInPicture().catch(() => {});
  }

  /** Stops capturing, and returns what was captured. */
  #endShare(): MediaStream | null {
    this.#attempt++;
    const stream = this.#stream;
    this.#stream = null;
    this.sharing = false;
    this.starting = false;
    if (stream) stopTracks(stream);
    return stream;
  }

  /** Receives all microphones, and the screen and its audio only from the watched user. */
  #subscribe(remotes: RemoteParticipant[]) {
    for (const participant of remotes) {
      const watched = participant.identity === this.watchingId;
      for (const publication of participant.trackPublications.values() as Iterable<RemoteTrackPublication>) {
        const wanted = publication.source === Track.Source.Microphone || (watched && isScreen(publication));
        if (publication.isDesired !== wanted) publication.setSubscribed(wanted);
      }
    }
    const watched = remotes.find((p) => p.identity === this.watchingId);
    this.#show((watched?.getTrackPublication(Track.Source.ScreenShare)?.videoTrack as RemoteVideoTrack) ?? null);
  }

  #show(track: RemoteVideoTrack | null) {
    if (track === this.track) return;
    this.track = track;
    this.#popoutVideo?.remove();
    this.#popoutVideo = null;
    this.poppedOut = false;
    void this.closePopout();
    if (track) this.#popoutVideo = this.#createPopoutVideo(track);
  }

  /**
   * The floating window closes when its video element leaves the page, so it gets an invisible one of its own outside
   * the conversation. It plays from the start, because only a video that has loaded can be popped out.
   */
  #createPopoutVideo(track: RemoteVideoTrack): HTMLVideoElement {
    const video = document.createElement("video");
    const hide = () => Object.assign(video.style, { width: "1px", height: "1px" });
    Object.assign(video.style, { position: "fixed", left: "0", top: "0", opacity: "0", pointerEvents: "none" });
    hide();
    video.ariaHidden = "true";
    video.muted = true;
    video.playsInline = true;
    video.srcObject = new MediaStream([track.mediaStreamTrack]);
    video.addEventListener("leavepictureinpicture", () => {
      hide();
      if (video !== this.#popoutVideo) return;
      this.poppedOut = false;
      track.detach(video);
      video.srcObject = new MediaStream([track.mediaStreamTrack]);
      void video.play().catch(() => {});
    });
    document.body.append(video);
    void video.play().catch(() => {});
    return video;
  }
}

function isScreen({ source }: RemoteTrackPublication): boolean {
  return source === Track.Source.ScreenShare || source === Track.Source.ScreenShareAudio;
}

/** Asks what to share. `getDisplayMedia` is used directly, as LiveKit's version can't offer audio along with a single window. */
function capture({ width, height, encoding }: VideoPreset, withAudio: boolean): Promise<MediaStream> {
  const audio: ScreenAudioConstraints = {
    restrictOwnAudio: true,
    channelCount: 2,
    // These are made for voices and would spoil music and games.
    echoCancellation: false,
    noiseSuppression: false,
    autoGainControl: false,
  };
  const options: DisplayMediaOptions = {
    video: { width: { max: width }, height: { max: height }, frameRate: encoding.maxFramerate },
    audio: withAudio && audio,
    systemAudio: withAudio ? "include" : "exclude",
    windowAudio: withAudio ? "system" : "exclude",
  };
  return navigator.mediaDevices.getDisplayMedia(options);
}

function stopTracks(stream: MediaStream) {
  for (const track of stream.getTracks()) track.stop();
}

async function unpublish(room: Room, stream: MediaStream) {
  stopTracks(stream);
  const published = [...room.localParticipant.trackPublications.values()].flatMap((p) => p.track ?? []);
  const tracks = published.filter((t) => stream.getTracks().includes(t.mediaStreamTrack));
  await room.localParticipant.unpublishTracks(tracks).catch((e) => console.warn("[screens] could not unpublish", e));
}

export const screens = new Screens();
