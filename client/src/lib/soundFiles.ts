// Turns an audio file the user picked into a sound for the soundboard: a part of at most `MAX_SOUND_SECONDS`, mixed
// down to mono and resampled, as a 16-bit WAV. The server only takes WAV, so it can check the length without
// decoding other formats; the webview decodes whatever it can play.
import { encodeWav } from "#lib/sounds.ts";

/** Matches the server's `SoundService.MaxDurationMs`. */
export const MAX_SOUND_SECONDS = 5;

/** Plenty for short effects, and a fifth of a megabyte per 5 s. */
const SAMPLE_RATE = 32_000;

/** Fades in and out this long, so a cut doesn't click. */
const FADE_SECONDS = 0.005;

/** Throws if the webview can't decode the file. */
export async function decodeSound(file: File): Promise<AudioBuffer> {
  const context = new AudioContext();
  try {
    return await context.decodeAudioData(await file.arrayBuffer());
  } finally {
    void context.close();
  }
}

/** The part from `start` on, at most `MAX_SOUND_SECONDS` long, as a WAV file with the given name. */
export async function cutSound(audio: AudioBuffer, start: number, name: string): Promise<File> {
  const seconds = Math.min(MAX_SOUND_SECONDS, audio.duration - start);
  const frames = Math.max(1, Math.floor(seconds * SAMPLE_RATE));
  // One output channel: the webview mixes stereo down to it.
  const context = new OfflineAudioContext(1, frames, SAMPLE_RATE);
  const source = context.createBufferSource();
  source.buffer = audio;
  source.connect(context.destination);
  source.start(0, start, seconds);
  const rendered = (await context.startRendering()).getChannelData(0);

  const fade = Math.floor(FADE_SECONDS * SAMPLE_RATE);
  const samples = new Int16Array(rendered.length);
  for (let i = 0; i < rendered.length; i++) {
    const level = Math.min(1, i / fade, (rendered.length - 1 - i) / fade);
    samples[i] = Math.round(32_767 * Math.max(-1, Math.min(1, rendered[i] * level)));
  }
  return new File([encodeWav(samples, SAMPLE_RATE)], `${name}.wav`, { type: "audio/wav" });
}
