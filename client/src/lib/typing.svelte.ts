// Who is typing in which conversation, from the gateway's `typing.started`, and telling the server when the
// signed-in user types. Nothing is stored: someone counts as typing until a few seconds after their last signal, or
// until their message arrives.
import { gateway } from "#lib/gateway.svelte.ts";
import type { Message, TypingData } from "#lib/types.ts";

/** How often to tell the server while the user keeps typing. The server passes on at most one signal per 2 s. */
const SEND_INTERVAL_MS = 3_000;
/** How long someone counts as typing after their last signal: two signals, with room for a slow network. */
const SHOW_MS = 7_000;

class Typing {
  /** User IDs by conversation, in the order they started. */
  #typing: Record<string, string[]> = $state({});
  #timers = new Map<string, ReturnType<typeof setTimeout>>();
  /** When the signed-in user's last signal was sent, by conversation. */
  #sentAt = new Map<string, number>();

  constructor() {
    gateway.on<TypingData>("typing.started", ({ conversationId, userId }) => this.#started(conversationId, userId));
    gateway.on<Message>("message.created", (m) => this.#stopped(m.conversationId, m.authorId));
    // Signals may have been missed while disconnected, and their ends too.
    gateway.on("ready", () => this.reset());
  }

  /** The others who are typing in the conversation. */
  in(conversationId: string): string[] {
    return this.#typing[conversationId] ?? [];
  }

  /** Call on every change to the text; it sends only as often as needed. */
  typed(conversationId: string) {
    const now = Date.now();
    if (now - (this.#sentAt.get(conversationId) ?? 0) < SEND_INTERVAL_MS) return;
    this.#sentAt.set(conversationId, now);
    gateway.send("typing.start", { conversationId });
  }

  /** After sending, typing again is a new start that others should hear about at once. */
  sent(conversationId: string) {
    this.#sentAt.delete(conversationId);
  }

  reset() {
    for (const timer of this.#timers.values()) clearTimeout(timer);
    this.#timers.clear();
    this.#sentAt.clear();
    this.#typing = {};
  }

  #started(conversationId: string, userId: string) {
    const key = `${conversationId}/${userId}`;
    clearTimeout(this.#timers.get(key));
    this.#timers.set(
      key,
      setTimeout(() => this.#stopped(conversationId, userId), SHOW_MS),
    );
    const typing = this.in(conversationId);
    if (!typing.includes(userId)) this.#typing[conversationId] = [...typing, userId];
  }

  #stopped(conversationId: string, userId: string) {
    const key = `${conversationId}/${userId}`;
    clearTimeout(this.#timers.get(key));
    this.#timers.delete(key);
    const typing = this.in(conversationId);
    if (typing.includes(userId)) this.#typing[conversationId] = typing.filter((id) => id !== userId);
  }
}

export const typing = new Typing();

/** "Jo is typing…", up to three names, then "Several people are typing…". */
export function typingText(names: string[]): string {
  if (names.length === 0) return "";
  if (names.length === 1) return `${names[0]} is typing…`;
  if (names.length <= 3) return `${names.slice(0, -1).join(", ")} and ${names.at(-1)} are typing…`;
  return "Several people are typing…";
}
