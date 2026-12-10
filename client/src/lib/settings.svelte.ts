// Persistent client settings. Stored in the webview's localStorage, which Tauri keeps
// per app identifier, so it survives restarts.

const STORAGE_KEY = "hollow.settings";

export const DEFAULT_SERVER_URL = "http://localhost:5080";

export interface Settings {
  serverUrl: string;
}

function load(): Settings {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (raw) return { serverUrl: DEFAULT_SERVER_URL, ...JSON.parse(raw) };
  } catch {
    // Corrupt or unavailable storage: fall back to defaults.
  }
  return { serverUrl: DEFAULT_SERVER_URL };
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

export function saveSettings(next: Settings) {
  settings.serverUrl = normalizeServerUrl(next.serverUrl);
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
