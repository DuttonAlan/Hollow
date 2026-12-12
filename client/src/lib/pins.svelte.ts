// The pinned messages of each conversation, loaded when the pins are shown and kept up to date by the gateway.
import { errorMessage } from "#lib/api.ts";
import { chat } from "#lib/chat.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { Message, MessageDeletedData, MessagePinData, PinnedMessages } from "#lib/types.ts";

export interface PinList {
  /** Most recently pinned first. */
  messages: Message[];
  loaded: boolean;
  loading: boolean;
  /** Pins may have changed since it was loaded. */
  stale: boolean;
  error: string | null;
}

class Pins {
  lists: Record<string, PinList> = $state({});
  /** Why the last pin or unpin failed, until it is dismissed or the next one works. */
  failure = $state<{ conversationId: string; message: string } | null>(null);

  constructor() {
    gateway.on("ready", () => this.#markStale());
    gateway.on<MessagePinData>("message.pinned", (data) => this.#onPinChanged(data));
    gateway.on<MessagePinData>("message.unpinned", (data) => this.#onPinChanged(data));
    gateway.on<Message>("message.updated", (m) => this.#onMessageUpdated(m));
    gateway.on<MessageDeletedData>("message.deleted", (data) => this.#remove(data.conversationId, data.id));
  }

  list(conversationId: string): PinList | undefined {
    return this.lists[conversationId];
  }

  async load(conversationId: string) {
    this.lists[conversationId] ??= { messages: [], loaded: false, loading: false, stale: false, error: null };
    const list = this.lists[conversationId];
    if (list.loading) return;
    list.loading = true;
    list.stale = false;
    list.error = null;
    try {
      const pinned = await session.api<PinnedMessages>(`/conversations/${conversationId}/pins`);
      chat.remember(pinned.users);
      list.messages = pinned.messages.filter((m) => !chat.isDeleted(m.id));
      list.loaded = true;
    } catch (e) {
      list.error = errorMessage(e);
    }
    list.loading = false;
    // A pin changed while this was loading.
    if (list.stale) void this.load(conversationId);
  }

  /** Pins or unpins the message, here at once and then on the server. */
  async set(message: Message, pinned: boolean) {
    const userId = session.user?.id;
    if (!userId) return;
    const { conversationId, id: messageId } = message;
    const change = { conversationId, messageId, pin: pinned ? { userId, pinnedAt: new Date().toISOString() } : null };
    const undo = { conversationId, messageId, pin: message.pin };
    this.failure = null;
    this.#apply(change, message);
    try {
      await session.api(`/messages/${messageId}/pin`, { method: pinned ? "PUT" : "DELETE" });
    } catch (e) {
      this.#apply(undo, message);
      this.failure = { conversationId, message: errorMessage(e) };
    }
  }

  #apply(data: MessagePinData, message: Message) {
    chat.applyPin(data);
    this.#onPinChanged(data, message);
  }

  reset() {
    this.lists = {};
    this.failure = null;
  }

  #markStale() {
    for (const [id, list] of Object.entries(this.lists)) {
      list.stale = true;
      if (list.loaded) void this.load(id);
    }
  }

  /** `message` is a copy to add if the list doesn't have it, otherwise it is looked for in the open thread. */
  #onPinChanged({ conversationId, messageId, pin }: MessagePinData, message?: Message) {
    const list = this.lists[conversationId];
    if (!list?.loaded) return;
    if (!pin) {
      this.#remove(conversationId, messageId);
      return;
    }
    const known = list.messages.find((m) => m.id === messageId);
    const copy = known ?? message ?? chat.threads[conversationId]?.messages.find((m) => m.id === messageId);
    if (!copy) {
      // Not loaded here, so its text has to come from the server.
      list.stale = true;
      void this.load(conversationId);
      return;
    }
    const pinnedCopy = { ...$state.snapshot(copy), pin };
    list.messages = [pinnedCopy, ...list.messages.filter((m) => m.id !== messageId)].sort(
      (a, b) => Date.parse(b.pin!.pinnedAt) - Date.parse(a.pin!.pinnedAt),
    );
  }

  #onMessageUpdated({ id, conversationId, content, editedAt }: Message) {
    const message = this.lists[conversationId]?.messages.find((m) => m.id === id);
    if (message) Object.assign(message, { content, editedAt });
  }

  #remove(conversationId: string, messageId: string) {
    const list = this.lists[conversationId];
    if (list) list.messages = list.messages.filter((m) => m.id !== messageId);
  }
}

export const pins = new Pins();
