// Everyone on the server, their profiles and statuses, and whom the signed-in user pinned, kept up to date by the
// gateway.
import { SvelteSet } from "svelte/reactivity";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { PinData, ReadyData, User } from "#lib/types.ts";

class People {
  /** By ID, the signed-in user included. */
  #users: Record<string, User> = $state({});
  #pinned = new SvelteSet<string>();

  constructor() {
    gateway.on<ReadyData>("ready", ({ users, pinnedUserIds }) => {
      this.#users = Object.fromEntries(users.map((u) => [u.id, u]));
      this.#pinned.clear();
      for (const id of pinnedUserIds) this.#pinned.add(id);
    });
    gateway.on<User>("user.created", (user) => (this.#users[user.id] = user));
    gateway.on<User>("user.updated", (user) => this.update(user));
    gateway.on<PinData>("pin.updated", ({ userId, isPinned }) => this.#apply(userId, isPinned));
  }

  /** Everyone except the signed-in user, in no particular order. */
  get others(): User[] {
    return Object.values(this.#users).filter((u) => u.id !== session.user?.id);
  }

  get(userId: string): User | undefined {
    return this.#users[userId];
  }

  /** Usernames are lower-case and never change. */
  byUsername(username: string): User | undefined {
    const name = username.toLowerCase();
    return Object.values(this.#users).find((u) => u.username === name);
  }

  /** "You" for the signed-in user. */
  name(userId: string): string {
    if (userId === session.user?.id) return "You";
    return this.#users[userId]?.displayName ?? "Someone";
  }

  /** Takes a new copy of a profile, the signed-in user's too. */
  update(user: User) {
    this.#users[user.id] = user;
    if (session.user?.id === user.id) session.user = { ...session.user, ...user };
  }

  isPinned(userId: string): boolean {
    return this.#pinned.has(userId);
  }

  /** Pins or unpins here at once and then on the server, which tells the user's other devices. */
  async setPinned(userId: string, pinned: boolean) {
    this.#apply(userId, pinned);
    try {
      await session.api(`/users/${userId}/pin`, { method: pinned ? "PUT" : "DELETE" });
    } catch (e) {
      console.warn("[people] could not change the pin", e);
      this.#apply(userId, !pinned);
    }
  }

  reset() {
    this.#users = {};
    this.#pinned.clear();
  }

  #apply(userId: string, pinned: boolean) {
    if (pinned) this.#pinned.add(userId);
    else this.#pinned.delete(userId);
  }
}

export const people = new People();
