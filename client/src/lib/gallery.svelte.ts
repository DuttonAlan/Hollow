// The images of each conversation, loaded page by page when its gallery is shown and kept up to date by the gateway.
import { errorMessage } from "#lib/api.ts";
import { chat } from "#lib/chat.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import { isImage, type GalleryImage, type GalleryPage, type Message, type MessageDeletedData } from "#lib/types.ts";

const PAGE_SIZE = 48;

export interface Gallery {
  /** Newest message first, and in their order within a message. */
  images: GalleryImage[];
  loaded: boolean;
  loading: boolean;
  /** There are older images on the server. */
  hasMore: boolean;
  /** Images may have been sent or deleted since it was loaded. */
  stale: boolean;
  error: string | null;
}

class Galleries {
  lists: Record<string, Gallery> = $state({});

  constructor() {
    gateway.on("ready", () => this.#markStale());
    gateway.on<Message>("message.created", (m) => this.#onMessage(m));
    gateway.on<MessageDeletedData>("message.deleted", ({ conversationId, id }) => {
      const gallery = this.lists[conversationId];
      if (gallery) gallery.images = gallery.images.filter((i) => i.messageId !== id);
    });
  }

  get(conversationId: string): Gallery | undefined {
    return this.lists[conversationId];
  }

  /** Loads the newest page, which replaces what was loaded. */
  async load(conversationId: string) {
    this.lists[conversationId] ??= {
      images: [],
      loaded: false,
      loading: false,
      hasMore: false,
      stale: false,
      error: null,
    };
    const gallery = this.lists[conversationId];
    if (gallery.loading) return;
    gallery.stale = false;
    const page = await this.#fetch(gallery, conversationId);
    if (page) {
      gallery.images = page.images;
      gallery.hasMore = page.hasMore;
      gallery.loaded = true;
    }
    // Something changed while this was loading.
    if (gallery.stale) void this.load(conversationId);
  }

  /** Loads the next older images. */
  async more(conversationId: string) {
    const gallery = this.lists[conversationId];
    const last = gallery?.images.at(-1);
    if (!gallery?.loaded || !gallery.hasMore || gallery.loading || gallery.error || !last) return;
    const page = await this.#fetch(gallery, conversationId, last.messageId);
    if (!page || gallery.stale) {
      if (gallery.stale) void this.load(conversationId);
      return;
    }
    const known = new Set(gallery.images.map((i) => i.image.id));
    gallery.images = [...gallery.images, ...page.images.filter((i) => !known.has(i.image.id))];
    gallery.hasMore = page.hasMore;
  }

  /** After a failure: loads again what failed. */
  retry(conversationId: string) {
    const gallery = this.lists[conversationId];
    if (!gallery?.loaded) {
      void this.load(conversationId);
      return;
    }
    gallery.error = null;
    void this.more(conversationId);
  }

  reset() {
    this.lists = {};
  }

  async #fetch(gallery: Gallery, conversationId: string, before?: string): Promise<GalleryPage | null> {
    gallery.loading = true;
    gallery.error = null;
    const params = new URLSearchParams({ limit: `${PAGE_SIZE}` });
    if (before) params.set("before", before);
    try {
      const page = await session.api<GalleryPage>(`/conversations/${conversationId}/images?${params}`);
      chat.remember(page.users);
      return { ...page, images: page.images.filter((i) => !chat.isDeleted(i.messageId)) };
    } catch (e) {
      gallery.error = errorMessage(e);
      return null;
    } finally {
      gallery.loading = false;
    }
  }

  #markStale() {
    for (const [id, gallery] of Object.entries(this.lists)) {
      gallery.stale = true;
      if (gallery.loaded) void this.load(id);
    }
  }

  /** New messages are the newest, so their images go first. */
  #onMessage(message: Message) {
    const gallery = this.lists[message.conversationId];
    if (!gallery?.loaded) return;
    const known = new Set(gallery.images.map((i) => i.image.id));
    const added = message.attachments
      .filter(isImage)
      .filter((a) => !known.has(a.id))
      .map((image) => ({ image, messageId: message.id, authorId: message.authorId, sentAt: message.createdAt }));
    if (added.length) gallery.images = [...added, ...gallery.images];
  }
}

export const gallery = new Galleries();
