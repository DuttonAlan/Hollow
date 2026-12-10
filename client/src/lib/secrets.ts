// Secrets such as the refresh token. In the desktop app they live in the OS credential store
// (macOS Keychain, Windows Credential Manager) via the commands in src-tauri/src/secrets.rs.
import { invoke, isTauri } from "@tauri-apps/api/core";

// The plain `vite dev` page in a browser has no credential store: there, secrets last for the tab only.
const PREFIX = "hollow.secret.";

export async function getSecret(key: string): Promise<string | null> {
  if (!isTauri()) return sessionStorage.getItem(PREFIX + key);
  return invoke<string | null>("secret_get", { key });
}

export async function setSecret(key: string, value: string): Promise<void> {
  if (!isTauri()) return sessionStorage.setItem(PREFIX + key, value);
  await invoke("secret_set", { key, value });
}

export async function deleteSecret(key: string): Promise<void> {
  if (!isTauri()) return sessionStorage.removeItem(PREFIX + key);
  await invoke("secret_delete", { key });
}
