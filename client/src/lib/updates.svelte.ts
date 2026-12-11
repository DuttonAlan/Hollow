// New versions of Hollow, from the project's GitHub releases through Tauri's updater. Checked at start and every few
// hours; a new version downloads in the background and installs when the user restarts Hollow for it.
import { isTauri } from "@tauri-apps/api/core";
import { relaunch } from "@tauri-apps/plugin-process";
import { check, type Update } from "@tauri-apps/plugin-updater";
import { errorMessage } from "#lib/api.ts";

const CHECK_INTERVAL_MS = 6 * 60 * 60 * 1000;

/** "current": the last check found nothing newer. */
export type UpdateStatus = "idle" | "checking" | "current" | "downloading" | "ready" | "installing" | "failed";

class Updates {
  /** Development builds aren't installed, so there is nothing to replace. */
  readonly available = isTauri() && !import.meta.env.DEV;
  status: UpdateStatus = $state("idle");
  /** The version found by the last check. */
  version: string | null = $state(null);
  error: string | null = $state(null);

  #update: Update | null = null;
  #timer: ReturnType<typeof setInterval> | undefined;

  start() {
    if (!this.available || this.#timer) return;
    void this.check();
    this.#timer = setInterval(() => void this.check(), CHECK_INTERVAL_MS);
  }

  async check() {
    if (!this.available || ["checking", "downloading", "ready", "installing"].includes(this.status)) return;
    this.status = "checking";
    this.error = null;
    try {
      const update = await check();
      if (!update) {
        this.status = "current";
        return;
      }
      this.version = update.version;
      this.status = "downloading";
      await update.download();
      this.#update = update;
      this.status = "ready";
    } catch (e) {
      console.warn("[updates] could not update", e);
      this.status = "failed";
      this.error = errorMessage(e);
    }
  }

  /** Installs the downloaded version and starts it. On Windows the installer closes Hollow by itself. */
  async restart() {
    if (!this.#update || this.status !== "ready") return;
    this.status = "installing";
    try {
      await this.#update.install();
      await relaunch();
    } catch (e) {
      console.warn("[updates] could not install", e);
      this.status = "failed";
      this.error = errorMessage(e);
    }
  }
}

export const updates = new Updates();
