// The server's own emoji, written as `:name:` in messages and reactions, kept up to date by the gateway. Their
// pictures are fetched the first time one is shown and kept for the session, as a picture never changes.
import { SvelteMap } from "svelte/reactivity";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { CustomEmoji, DeletedData, ReadyData } from "#lib/types.ts";

/** Matches the server's rule for names: 2 to 30 lower-case letters, digits or underscores. */
export const NAME_PATTERN = "[a-z0-9_]{2,30}";
export const MAX_NAME_LENGTH = 30;
const WRITTEN = new RegExp(`^:(${NAME_PATTERN}):$`);

class CustomEmojiStore {
  #byName: Record<string, CustomEmoji> = $state({});
  /** Object URLs of the pictures by emoji ID, once they are here. */
  #urls = new SvelteMap<string, string>();
  #loading = new Set<string>();

  constructor() {
    gateway.on<ReadyData>("ready", ({ emoji }) => {
      this.#byName = Object.fromEntries(emoji.map((e) => [e.name, e]));
      const ids = new Set(emoji.map((e) => e.id));
      for (const id of [...this.#urls.keys()]) if (!ids.has(id)) this.#forget(id);
    });
    gateway.on<CustomEmoji>("emoji.created", (emoji) => this.#add(emoji));
    gateway.on<DeletedData>("emoji.deleted", ({ id }) => this.#remove(id));
  }

  /** By name. */
  get all(): CustomEmoji[] {
    return Object.values(this.#byName).sort((a, b) => a.name.localeCompare(b.name));
  }

  byName(name: string): CustomEmoji | undefined {
    return this.#byName[name];
  }

  /** The emoji that the text is, if it is `:name:` of one that exists. */
  parse(text: string): CustomEmoji | undefined {
    const name = WRITTEN.exec(text)?.[1];
    return name ? this.#byName[name] : undefined;
  }

  /** Whether the text has the form of a custom emoji, whether or not one has that name. */
  isWritten(text: string): boolean {
    return WRITTEN.test(text);
  }

  /** The picture's URL once it has been fetched. Asking for it starts fetching it. */
  url(emoji: CustomEmoji): string | undefined {
    const url = this.#urls.get(emoji.id);
    if (!url && !this.#loading.has(emoji.id)) this.#load(emoji.id);
    return url;
  }

  async create(file: File, name: string): Promise<CustomEmoji> {
    const emoji = await session.upload<CustomEmoji>("/emoji", file, { fields: { name } });
    this.#add(emoji);
    return emoji;
  }

  async remove(id: string) {
    await session.api(`/emoji/${id}`, { method: "DELETE" });
    this.#remove(id);
  }

  reset() {
    this.#byName = {};
    for (const id of [...this.#urls.keys()]) this.#forget(id);
    this.#loading.clear();
  }

  #add(emoji: CustomEmoji) {
    this.#byName[emoji.name] = emoji;
  }

  #remove(id: string) {
    const emoji = Object.values(this.#byName).find((e) => e.id === id);
    if (emoji) delete this.#byName[emoji.name];
    this.#forget(id);
  }

  /** Starts only after the current render, which may not change state. */
  #load(id: string) {
    this.#loading.add(id);
    queueMicrotask(() => this.#fetch(id));
  }

  #fetch(id: string) {
    session.blob(`/emoji/${id}`).then(
      (blob) => {
        if (!this.#loading.delete(id)) return;
        this.#urls.set(id, URL.createObjectURL(blob));
      },
      (e: unknown) => {
        // Tried again the next time it's shown.
        console.warn("[emoji] could not load a picture", e);
        setTimeout(() => this.#loading.delete(id), 10_000);
      },
    );
  }

  #forget(id: string) {
    const url = this.#urls.get(id);
    if (url) URL.revokeObjectURL(url);
    this.#urls.delete(id);
    this.#loading.delete(id);
  }
}

export const customEmoji = new CustomEmojiStore();

/**
 * A name for an emoji from a file name: lower-case, with anything but letters, digits and underscores made an
 * underscore.
 */
export function nameFromFile(fileName: string): string {
  return fileName
    .replace(/\.[^.]*$/, "")
    .toLowerCase()
    .replace(/[^a-z0-9_]+/g, "_")
    .replace(/^_+|_+$/g, "")
    .slice(0, MAX_NAME_LENGTH);
}
