// The message the composer of each conversation answers, chosen in the message list.
import type { Message } from "#lib/types.ts";

class Replies {
  #to: Record<string, Message> = $state({});
  /** Goes up each time a reply is started, so the composer takes the focus even if it answered that message before. */
  started = $state(0);

  to(conversationId: string): Message | undefined {
    return this.#to[conversationId];
  }

  start(message: Message) {
    this.#to[message.conversationId] = message;
    this.started++;
  }

  cancel(conversationId: string) {
    delete this.#to[conversationId];
  }

  reset() {
    this.#to = {};
  }
}

export const replies = new Replies();
