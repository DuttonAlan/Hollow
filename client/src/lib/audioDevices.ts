// Microphones and speakers of this computer.
import { Room, supportsAudioOutputSelection } from "livekit-client";
import type { AudioDevice } from "#lib/settings.svelte.ts";

export type AudioDeviceKind = "audioinput" | "audiooutput";

/** False in WebKit (macOS), which always plays calls on the system's output. */
export const canChooseSpeaker = supportsAudioOutputSelection();

/** Chromium lists these in addition to the devices they stand for. */
const ALIASES = ["default", "communications"];

/**
 * Devices without a name are left out: the webview only reveals names once the microphone may be used. With
 * `ask`, the user is asked to allow that if needed.
 */
export async function listAudioDevices(kind: AudioDeviceKind, ask = false): Promise<AudioDevice[]> {
  const devices = await Room.getLocalDevices(kind, ask);
  return devices
    .filter((d) => d.deviceId && d.label && !ALIASES.includes(d.deviceId))
    .map((d) => ({ id: d.deviceId, label: d.label }));
}

/** The current ID of a saved device, or undefined if it isn't connected (or not known yet). */
export async function findAudioDevice(kind: AudioDeviceKind, saved: AudioDevice | null): Promise<string | undefined> {
  if (!saved) return undefined;
  const devices = await listAudioDevices(kind).catch(() => []);
  return (devices.find((d) => d.id === saved.id) ?? devices.find((d) => d.label === saved.label))?.id;
}
