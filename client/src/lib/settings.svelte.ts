// Persistent client settings. Stored in the webview's localStorage, which Tauri keeps
// per app identifier, so it survives restarts.

const STORAGE_KEY = "hollow.settings";

export const DEFAULT_SERVER_URL = "http://localhost:5080";

/** Labels are saved too, because webviews can give a device a new ID after a restart. */
export interface AudioDevice {
  id: string;
  label: string;
}

export type ShareQuality = "720p30" | "1080p30" | "1080p60";

export interface Settings {
  serverUrl: string;
  /** The sidebar lists groups and direct messages in their own categories, or all in one list. */
  conversationList: "separate" | "together";
  /** Used in calls. Null follows the system's default. */
  microphone: AudioDevice | null;
  speaker: AudioDevice | null;
  /** The last choices for sharing a screen. */
  shareQuality: ShareQuality;
  shareAudio: boolean;
}

const DEFAULTS: Settings = {
  serverUrl: DEFAULT_SERVER_URL,
  conversationList: "separate",
  microphone: null,
  speaker: null,
  shareQuality: "1080p30",
  shareAudio: false,
};

function load(): Settings {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (raw) return { ...DEFAULTS, ...JSON.parse(raw) };
  } catch {
    // Corrupt or unavailable storage: fall back to defaults.
  }
  return { ...DEFAULTS };
}

export const settings: Settings = $state(load());

/** False until a server URL has been saved once, i.e. on first start. */
export function hasSavedServer(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) !== null;
  } catch {
    return false;
  }
}

/** Changes the given settings and keeps the others. */
export function saveSettings(changes: Partial<Settings>) {
  Object.assign(settings, changes);
  settings.serverUrl = normalizeServerUrl(settings.serverUrl);
  localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
}

/** Trims whitespace and trailing slashes; adds http:// if no scheme was given. */
export function normalizeServerUrl(url: string): string {
  let u = url.trim().replace(/\/+$/, "");
  if (u && !/^https?:\/\//i.test(u)) u = `http://${u}`;
  return u;
}

/** ws(s):// URL of the gateway for an http(s):// server URL. */
export function gatewayUrl(serverUrl: string): string {
  return `${serverUrl.replace(/^http/i, "ws")}/ws`;
}
