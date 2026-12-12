// Hollow's sounds, generated here instead of shipped as files: a few soft notes each. They play on the speakers
// chosen for calls, and so do the soundboard's.
import { canChooseSpeaker, findAudioDevice } from "#lib/audioDevices.ts";
import { settings } from "#lib/settings.svelte.ts";

const SAMPLE_RATE = 22_050;

interface Sound {
  length: number;
  volume: number;
  /** How fast each note dies away. */
  decay: number;
  notes: { start: number; frequency: number }[];
}

/** Two notes and a pause, repeated while a call rings. */
const RINGTONE: Sound = {
  length: 3,
  volume: 0.25,
  decay: 5,
  notes: [
    { start: 0, frequency: 587.33 },
    { start: 0.3, frequency: 880 },
    { start: 0.9, frequency: 587.33 },
    { start: 1.2, frequency: 880 },
  ],
};

const MESSAGE: Sound = {
  length: 0.6,
  volume: 0.15,
  decay: 9,
  notes: [
    { start: 0, frequency: 880 },
    { start: 0.08, frequency: 1318.51 },
  ],
};

const JOINED: Sound = {
  length: 0.7,
  volume: 0.18,
  decay: 8,
  notes: [
    { start: 0, frequency: 523.25 },
    { start: 0.12, frequency: 783.99 },
  ],
};

const LEFT: Sound = {
  length: 0.7,
  volume: 0.18,
  decay: 8,
  notes: [
    { start: 0, frequency: 783.99 },
    { start: 0.12, frequency: 523.25 },
  ],
};

const urls = new Map<Sound, string>();

function url(sound: Sound): string {
  let url = urls.get(sound);
  if (!url) {
    url = URL.createObjectURL(createWav(sound));
    urls.set(sound, url);
  }
  return url;
}

/** Plays until the returned function is called. */
export function playRingtone(): () => void {
  const audio = new Audio(url(RINGTONE));
  audio.loop = true;
  let stopped = false;

  void (async () => {
    await useSpeaker(audio);
    if (stopped) return;
    await audio.play().catch((e: unknown) => {
      // Stopping it before it has started also ends up here.
      if (!stopped) console.warn("[sounds] could not play the ringtone", e);
    });
  })();

  return () => {
    stopped = true;
    audio.pause();
  };
}

/** Plays the ringtone once. */
export async function playTestSound() {
  const audio = new Audio(url(RINGTONE));
  await useSpeaker(audio);
  await audio.play();
}

export function playMessageSound() {
  void playOnce(MESSAGE);
}

export function playJoinedSound() {
  void playOnce(JOINED);
}

export function playLeftSound() {
  void playOnce(LEFT);
}

async function playOnce(sound: Sound) {
  const audio = new Audio(url(sound));
  await useSpeaker(audio);
  await audio.play().catch((e: unknown) => console.warn("[sounds] could not play", e));
}

/** Plays a sound from a URL once, at a volume from 0 to 1. The promise is settled once it has started. */
export async function playUrl(url: string, volume: number): Promise<void> {
  const audio = new Audio(url);
  audio.volume = Math.min(1, Math.max(0, volume));
  await useSpeaker(audio);
  await audio.play();
}

async function useSpeaker(audio: HTMLAudioElement) {
  const speaker = canChooseSpeaker ? await findAudioDevice("audiooutput", settings.speaker) : undefined;
  if (speaker) await audio.setSinkId(speaker).catch(() => {});
}

/** 16-bit mono PCM. */
function createWav({ length, volume, decay, notes }: Sound): Blob {
  const samples = new Int16Array(Math.round(SAMPLE_RATE * length));
  for (const { start, frequency } of notes) {
    const from = Math.round(start * SAMPLE_RATE);
    for (let i = from; i < samples.length; i++) {
      const t = (i - from) / SAMPLE_RATE;
      // Fades in over 10 ms, so the note doesn't start with a click, and then dies away.
      const level = volume * Math.min(1, t / 0.01) * Math.exp(-decay * t);
      samples[i] += Math.round(32_767 * level * Math.sin(2 * Math.PI * frequency * t));
    }
  }
  return encodeWav(samples, SAMPLE_RATE);
}

/** A WAV file of 16-bit mono PCM samples. */
export function encodeWav(samples: Int16Array<ArrayBuffer>, sampleRate: number): Blob {
  const header = new DataView(new ArrayBuffer(44));
  const text = (offset: number, value: string) =>
    [...value].forEach((c, i) => header.setUint8(offset + i, c.charCodeAt(0)));
  text(0, "RIFF");
  header.setUint32(4, 36 + samples.byteLength, true);
  text(8, "WAVEfmt ");
  header.setUint32(16, 16, true);
  header.setUint16(20, 1, true);
  header.setUint16(22, 1, true);
  header.setUint32(24, sampleRate, true);
  header.setUint32(28, sampleRate * 2, true);
  header.setUint16(32, 2, true);
  header.setUint16(34, 16, true);
  text(36, "data");
  header.setUint32(40, samples.byteLength, true);
  return new Blob([header, samples], { type: "audio/wav" });
}
