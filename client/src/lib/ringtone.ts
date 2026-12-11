// The ringtone, generated here instead of shipped as a file: two soft notes and a pause, repeated.
import { canChooseSpeaker, findAudioDevice } from "#lib/audioDevices.ts";
import { settings } from "#lib/settings.svelte.ts";

const SAMPLE_RATE = 22_050;
const LENGTH_S = 3;
const NOTES = [
  { start: 0, frequency: 587.33 },
  { start: 0.3, frequency: 880 },
  { start: 0.9, frequency: 587.33 },
  { start: 1.2, frequency: 880 },
];

let url: string | undefined;

/** Plays until the returned function is called, on the speakers chosen for calls. */
export function playRingtone(): () => void {
  url ??= URL.createObjectURL(createWav());
  const audio = new Audio(url);
  audio.loop = true;
  let stopped = false;

  void (async () => {
    const speaker = canChooseSpeaker ? await findAudioDevice("audiooutput", settings.speaker) : undefined;
    if (speaker) await audio.setSinkId(speaker).catch(() => {});
    if (stopped) return;
    await audio.play().catch((e: unknown) => {
      // Stopping it before it has started also ends up here.
      if (!stopped) console.warn("[ringtone] could not play", e);
    });
  })();

  return () => {
    stopped = true;
    audio.pause();
  };
}

/** Plays the ringtone once, on the speakers chosen for calls. */
export async function playTestSound() {
  url ??= URL.createObjectURL(createWav());
  const audio = new Audio(url);
  const speaker = canChooseSpeaker ? await findAudioDevice("audiooutput", settings.speaker) : undefined;
  if (speaker) await audio.setSinkId(speaker).catch(() => {});
  await audio.play();
}

/** 16-bit mono PCM. */
function createWav(): Blob {
  const samples = new Int16Array(SAMPLE_RATE * LENGTH_S);
  for (const { start, frequency } of NOTES) {
    const from = Math.round(start * SAMPLE_RATE);
    for (let i = from; i < samples.length; i++) {
      const t = (i - from) / SAMPLE_RATE;
      // Fades in over 10 ms, so the note doesn't start with a click, and then dies away.
      const volume = 0.25 * Math.min(1, t / 0.01) * Math.exp(-5 * t);
      samples[i] += Math.round(32_767 * volume * Math.sin(2 * Math.PI * frequency * t));
    }
  }

  const header = new DataView(new ArrayBuffer(44));
  const text = (offset: number, value: string) =>
    [...value].forEach((c, i) => header.setUint8(offset + i, c.charCodeAt(0)));
  text(0, "RIFF");
  header.setUint32(4, 36 + samples.byteLength, true);
  text(8, "WAVEfmt ");
  header.setUint32(16, 16, true);
  header.setUint16(20, 1, true);
  header.setUint16(22, 1, true);
  header.setUint32(24, SAMPLE_RATE, true);
  header.setUint32(28, SAMPLE_RATE * 2, true);
  header.setUint16(32, 2, true);
  header.setUint16(34, 16, true);
  text(36, "data");
  header.setUint32(40, samples.byteLength, true);
  return new Blob([header, samples], { type: "audio/wav" });
}
