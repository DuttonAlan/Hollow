// Who is online, kept up to date by the gateway.
import { SvelteSet } from "svelte/reactivity";
import { gateway } from "#lib/gateway.svelte.ts";
import { people } from "#lib/people.svelte.ts";
import type { Availability, PresenceData, ReadyData } from "#lib/types.ts";

class Presence {
  #online = new SvelteSet<string>();
  /** Changes since the connection opened. They can overtake `ready`, whose list is then older than they are. */
  #early: PresenceData[] | null = null;

  constructor() {
    gateway.on("hello", () => (this.#early = []));
    gateway.on<ReadyData>("ready", ({ onlineUserIds }) => {
      this.#online.clear();
      for (const id of onlineUserIds) this.#online.add(id);
      for (const change of this.#early ?? []) this.#apply(change);
      this.#early = null;
    });
    gateway.on<PresenceData>("presence.updated", (change) => {
      this.#early?.push(change);
      this.#apply(change);
    });
  }

  /** False while the server can't be reached, when nobody's status is known. Short interruptions don't count. */
  get known(): boolean {
    return gateway.status === "connected" || gateway.status === "connecting";
  }

  isOnline(userId: string): boolean {
    return this.known && this.#online.has(userId);
  }

  /** What the user chose to show while online, or null while they are offline. */
  status(userId: string): Availability | null {
    if (!this.isOnline(userId)) return null;
    return people.get(userId)?.availability ?? "online";
  }

  reset() {
    this.#online.clear();
  }

  #apply({ userId, isOnline }: PresenceData) {
    if (isOnline) this.#online.add(userId);
    else this.#online.delete(userId);
  }
}

export const presence = new Presence();
