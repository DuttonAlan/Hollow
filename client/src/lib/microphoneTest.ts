// Tests the microphone outside a call: measures its level and can play it back. Holds the microphone until stopped.
import { canChooseSpeaker, findAudioDevice } from "#lib/audioDevices.ts";
import { settings } from "#lib/settings.svelte.ts";

/** Quieter than this shows as nothing, and the scale up to 0 dB is linear in decibels. */
const FLOOR_DB = -60;
/** How much of the previous level is kept per frame, so the meter falls back smoothly. */
const DECAY = 0.85;

export class MicrophoneTest {
  #stream: MediaStream | null = null;
  #context: AudioContext | null = null;
  #player: HTMLAudioElement | null = null;
  #frame = 0;
  #stopped = false;
  #level = 0;

  /** Throws if the microphone can't be used. `onLevel` gets 0–1 on every frame until stopped. */
  async start(onLevel: (level: number) => void, hearSelf: boolean) {
    const deviceId = await findAudioDevice("audioinput", settings.microphone);
    const stream = await navigator.mediaDevices.getUserMedia({
      audio: {
        ...(deviceId ? { deviceId: { exact: deviceId } } : {}),
        noiseSuppression: settings.noiseSuppression,
        echoCancellation: true,
        autoGainControl: true,
      },
    });
    if (this.#stopped) {
      for (const track of stream.getTracks()) track.stop();
      return;
    }
    this.#stream = stream;

    const context = new AudioContext();
    this.#context = context;
    const analyser = context.createAnalyser();
    analyser.fftSize = 1024;
    context.createMediaStreamSource(stream).connect(analyser);
    const samples = new Float32Array(analyser.fftSize);
    const measure = () => {
      analyser.getFloatTimeDomainData(samples);
      let sum = 0;
      for (const sample of samples) sum += sample * sample;
      const db = 10 * Math.log10(sum / samples.length || 1e-12);
      const level = Math.min(1, Math.max(0, (db - FLOOR_DB) / -FLOOR_DB));
      this.#level = Math.max(level, this.#level * DECAY);
      onLevel(this.#level);
      this.#frame = requestAnimationFrame(measure);
    };
    measure();

    await this.setHearSelf(hearSelf);
  }

  /** Plays the microphone back, on the speakers chosen for calls. */
  async setHearSelf(on: boolean) {
    if (!this.#stream || this.#stopped) return;
    if (!on) {
      this.#player?.pause();
      return;
    }
    if (!this.#player) {
      const player = new Audio();
      player.srcObject = this.#stream;
      const speaker = canChooseSpeaker ? await findAudioDevice("audiooutput", settings.speaker) : undefined;
      if (speaker) await player.setSinkId(speaker).catch(() => {});
      if (this.#stopped) return;
      this.#player = player;
    }
    await this.#player.play().catch((e: unknown) => console.warn("[microphone test] could not play back", e));
  }

  /** Releases the microphone. Safe to call more than once, also while starting. */
  stop() {
    this.#stopped = true;
    cancelAnimationFrame(this.#frame);
    this.#player?.pause();
    if (this.#player) this.#player.srcObject = null;
    this.#player = null;
    for (const track of this.#stream?.getTracks() ?? []) track.stop();
    this.#stream = null;
    void this.#context?.close();
    this.#context = null;
  }
}
