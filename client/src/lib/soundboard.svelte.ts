// The soundboard: the server's sounds, kept up to date by the gateway, and playing them in the call this client is in.
// Nothing is mixed into the microphone: the server passes on who played which sound, and every client in the call
// plays it itself, at its own soundboard volume and on the call's speakers.
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import { settings } from "#lib/settings.svelte.ts";
import { playUrl } from "#lib/sounds.ts";
import type { DeletedData, ReadyData, Sound, SoundPlayedData } from "#lib/types.ts";
import { voice } from "#lib/voice.svelte.ts";

/** Matches the server's `SoundboardRelay.MinInterval`: sooner, the others wouldn't hear it. */
const COOLDOWN_MS = 1_000;
/** How long the call shows who played a sound. */
const SHOWN_MS = 3_000;

class Soundboard {
  /** Oldest first. */
  sounds: Sound[] = $state([]);
  /** Shortly after the user played a sound, when the next one would only play here. */
  coolingDown = $state(false);
  /** Who played which sound in the call a moment ago. */
  lastPlayed: { userId: string; sound: Sound } | null = $state(null);

  /** Object URLs of the audio by sound ID, fetched the first time each is played. */
  #urls = new Map<string, Promise<string>>();
  #shownTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    gateway.on<ReadyData>("ready", ({ sounds }) => {
      this.sounds = sounds;
      const ids = new Set(sounds.map((s) => s.id));
      for (const id of [...this.#urls.keys()]) if (!ids.has(id)) this.#forget(id);
    });
    gateway.on<Sound>("sound.created", (sound) => this.#add(sound));
    gateway.on<DeletedData>("sound.deleted", ({ id }) => this.#remove(id));
    gateway.on<SoundPlayedData>("sound.played", ({ conversationId, soundId, userId }) => {
      const sound = this.sounds.find((s) => s.id === soundId);
      if (sound && voice.conversationId === conversationId && voice.status !== "idle") void this.#play(sound, userId);
    });
  }

  /** Plays the sound to everyone in the user's call, the user too. */
  play(sound: Sound) {
    const conversationId = voice.conversationId;
    const me = session.user?.id;
    if (!conversationId || !me || this.coolingDown) return;
    gateway.send("sound.play", { conversationId, soundId: sound.id });
    this.coolingDown = true;
    setTimeout(() => (this.coolingDown = false), COOLDOWN_MS);
    void this.#play(sound, me);
  }

  /** Plays the sound only here, such as to try it in the settings. Throws if it can't be played. */
  async preview(sound: Sound) {
    await playUrl(await this.#url(sound.id), settings.soundboardVolume);
  }

  async create(file: File, name: string, emoji: string | null): Promise<Sound> {
    const sound = await session.upload<Sound>("/sounds", file, { fields: { name, ...(emoji ? { emoji } : {}) } });
    this.#add(sound);
    return sound;
  }

  async remove(id: string) {
    await session.api(`/sounds/${id}`, { method: "DELETE" });
    this.#remove(id);
  }

  reset() {
    this.sounds = [];
    this.lastPlayed = null;
    for (const id of [...this.#urls.keys()]) this.#forget(id);
  }

  async #play(sound: Sound, userId: string) {
    this.lastPlayed = { userId, sound };
    clearTimeout(this.#shownTimer);
    this.#shownTimer = setTimeout(() => (this.lastPlayed = null), SHOWN_MS);
    try {
      await playUrl(await this.#url(sound.id), settings.soundboardVolume);
    } catch (e) {
      console.warn("[soundboard] could not play", e);
    }
  }

  #url(id: string): Promise<string> {
    let url = this.#urls.get(id);
    if (!url) {
      url = session.blob(`/sounds/${id}`).then((blob) => URL.createObjectURL(blob));
      // Tried again the next time it's played.
      url.catch(() => this.#urls.delete(id));
      this.#urls.set(id, url);
    }
    return url;
  }

  #add(sound: Sound) {
    if (!this.sounds.some((s) => s.id === sound.id)) this.sounds = [...this.sounds, sound];
  }

  #remove(id: string) {
    this.sounds = this.sounds.filter((s) => s.id !== id);
    this.#forget(id);
  }

  #forget(id: string) {
    this.#urls.get(id)?.then((url) => URL.revokeObjectURL(url), () => {});
    this.#urls.delete(id);
  }
}

export const soundboard = new Soundboard();
