// Saves files to the user's Downloads folder. The webview does the download, so large files never sit in memory.
// Its requests can't carry the access token; the server makes a link for it that works for a minute.
import { isTauri } from "@tauri-apps/api/core";
import { listen } from "@tauri-apps/api/event";
import { session } from "#lib/session.svelte.ts";
import { settings } from "#lib/settings.svelte.ts";
import type { DownloadLink } from "#lib/types.ts";

export type DownloadState = "saving" | "saved" | "failed";

/** Sent by src-tauri/src/downloads.rs. */
interface DownloadUpdate {
  url: string;
  state: "started" | "saved" | "failed";
}

const START_TIMEOUT_MS = 30_000;

class Downloads {
  /** The latest download of each attachment. Stays empty in a browser, which shows downloads itself. */
  states: Record<string, DownloadState> = $state({});

  /** Downloads that aren't finished: the frame each runs in and the timer that gives up if it never starts. */
  #open = new Map<string, { frame: HTMLIFrameElement; timeout: ReturnType<typeof setTimeout> }>();

  constructor() {
    if (isTauri()) void listen<DownloadUpdate>("download", ({ payload }) => this.#onUpdate(payload));
  }

  async save(attachmentId: string) {
    if (this.states[attachmentId] === "saving" || this.#open.has(attachmentId)) return;
    if (isTauri()) this.states[attachmentId] = "saving";
    try {
      const link = await session.api<DownloadLink>(`/attachments/${attachmentId}/link`, { method: "POST" });
      this.#start(attachmentId, settings.serverUrl + link.url);
    } catch (e) {
      console.warn("[downloads] could not get a link", e);
      this.states[attachmentId] = "failed";
    }
  }

  /** In a frame, so that an error page from the server can't replace the app. */
  #start(id: string, url: string) {
    const frame = document.createElement("iframe");
    frame.hidden = true;
    frame.src = url;
    document.body.append(frame);
    const timeout = setTimeout(() => {
      this.#close(id);
      if (isTauri()) this.states[id] = "failed";
    }, START_TIMEOUT_MS);
    this.#open.set(id, { frame, timeout });
  }

  #onUpdate({ url, state }: DownloadUpdate) {
    const id = /\/attachments\/([^/]+)\/download/.exec(url)?.[1];
    if (!id) return;
    if (state === "started") {
      clearTimeout(this.#open.get(id)?.timeout);
    } else {
      this.#close(id);
      this.states[id] = state;
    }
  }

  #close(id: string) {
    const download = this.#open.get(id);
    clearTimeout(download?.timeout);
    download?.frame.remove();
    this.#open.delete(id);
  }
}

export const downloads = new Downloads();
