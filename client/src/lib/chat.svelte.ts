// Conversations and their messages, kept up to date by the gateway.
// Sending is optimistic: the message shows at once and is matched to the server's copy by its nonce.
import { errorMessage } from "#lib/api.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { Conversation, Message, MessagePage, ReadyData, User } from "#lib/types.ts";

export interface ChatMessage extends Message {
  /** Only on messages that haven't reached the server yet. */
  status?: "sending" | "failed";
}

export interface Thread {
  /** Confirmed messages in ID (= time) order, followed by unconfirmed ones. */
  messages: ChatMessage[];
  hasMore: boolean;
  loaded: boolean;
  loading: boolean;
  error: string | null;
}

const PAGE_SIZE = 50;

class Chat {
  /** Most recently active first. */
  conversations: Conversation[] = $state([]);
  threads: Record<string, Thread> = $state({});
  /** True once the conversation list has arrived from the server. */
  loaded = $state(false);

  constructor() {
    gateway.on<ReadyData>("ready", (data) => this.#onReady(data));
    gateway.on<Conversation>("conversation.created", (c) => this.upsert(c));
    gateway.on<Message>("message.created", (m) => this.#receive(m));
  }

  get(id: string): Conversation | undefined {
    return this.conversations.find((c) => c.id === id);
  }

  /** The member who isn't the signed-in user, for direct conversations. */
  partner(conversation: Conversation): User | undefined {
    return conversation.members.find((m) => m.id !== session.user?.id) ?? conversation.members[0];
  }

  title(conversation: Conversation): string {
    return conversation.name ?? this.partner(conversation)?.displayName ?? "Conversation";
  }

  member(conversation: Conversation, userId: string): User | undefined {
    return conversation.members.find((m) => m.id === userId);
  }

  upsert(conversation: Conversation) {
    const i = this.conversations.findIndex((c) => c.id === conversation.id);
    if (i >= 0) this.conversations[i] = conversation;
    else this.conversations.push(conversation);
    this.#sort();
  }

  /** Opens (or creates) the direct conversation with a user and returns its ID. */
  async openDirect(userId: string): Promise<string> {
    const conversation = await session.api<Conversation>("/conversations/direct", { method: "POST", body: { userId } });
    this.upsert(conversation);
    return conversation.id;
  }

  /** Loads the newest page, or merges it into what is already loaded. */
  async loadLatest(conversationId: string) {
    const thread = this.#thread(conversationId);
    if (thread.loading) return;
    thread.loading = true;
    thread.error = null;
    try {
      const page = await session.api<MessagePage>(`/conversations/${conversationId}/messages?limit=${PAGE_SIZE}`);
      // More was missed than one page holds: drop the old messages rather than leave a hole.
      const newestKnown = thread.messages.findLast((m) => !m.status)?.id;
      const gap = thread.loaded && page.hasMore && !!newestKnown && page.messages[0].id > newestKnown;
      if (gap) thread.messages = thread.messages.filter((m) => m.status);

      page.messages.forEach((m) => this.#insert(thread, m));
      if (!thread.loaded || gap) thread.hasMore = page.hasMore;
      thread.loaded = true;
    } catch (e) {
      thread.error = errorMessage(e);
    } finally {
      thread.loading = false;
    }
  }

  async loadOlder(conversationId: string) {
    const thread = this.threads[conversationId];
    const oldest = thread?.messages.find((m) => !m.status);
    if (!thread?.loaded || !thread.hasMore || thread.loading || !oldest) return;
    thread.loading = true;
    try {
      const page = await session.api<MessagePage>(
        `/conversations/${conversationId}/messages?limit=${PAGE_SIZE}&before=${oldest.id}`,
      );
      thread.messages = [...page.messages.filter((m) => m.id < oldest.id), ...thread.messages];
      thread.hasMore = page.hasMore;
    } catch (e) {
      thread.error = errorMessage(e);
    } finally {
      thread.loading = false;
    }
  }

  send(conversationId: string, content: string) {
    const user = session.user;
    if (!user) return;
    const nonce = crypto.randomUUID();
    this.#thread(conversationId).messages.push({
      id: `local-${nonce}`,
      conversationId,
      authorId: user.id,
      content,
      createdAt: new Date().toISOString(),
      nonce,
      status: "sending",
    });
    void this.#post(conversationId, nonce);
  }

  retry(conversationId: string, nonce: string) {
    const message = this.#pending(conversationId, nonce);
    if (!message) return;
    message.status = "sending";
    void this.#post(conversationId, nonce);
  }

  discard(conversationId: string, nonce: string) {
    const thread = this.threads[conversationId];
    if (thread) thread.messages = thread.messages.filter((m) => !(m.status && m.nonce === nonce));
  }

  reset() {
    this.conversations = [];
    this.threads = {};
    this.loaded = false;
  }

  async #post(conversationId: string, nonce: string) {
    const content = this.#pending(conversationId, nonce)?.content;
    if (content === undefined) return;
    try {
      const message = await session.api<Message>(`/conversations/${conversationId}/messages`, {
        method: "POST",
        body: { content, nonce },
      });
      this.#receive(message);
    } catch (e) {
      console.warn("[chat] send failed", e);
      const message = this.#pending(conversationId, nonce);
      if (message) message.status = "failed";
    }
  }

  #onReady(data: ReadyData) {
    session.user = data.user;
    this.conversations = data.conversations;
    this.#sort();
    this.loaded = true;
    // Catch up on anything missed while disconnected.
    for (const [id, thread] of Object.entries(this.threads)) {
      if (thread.loaded) void this.loadLatest(id);
    }
  }

  #receive(message: Message) {
    const conversation = this.get(message.conversationId);
    if (!conversation) {
      // Not known yet (e.g. created while this client was reconnecting).
      void session.api<Conversation[]>("/conversations").then((list) => {
        this.conversations = list;
        this.#sort();
      });
    } else if (!conversation.lastMessage || message.id > conversation.lastMessage.id) {
      conversation.lastMessage = message;
      conversation.lastActivityAt = message.createdAt;
      this.#sort();
    }

    const thread = this.threads[message.conversationId];
    if (thread) this.#insert(thread, message);
  }

  /** Adds a confirmed message in ID order, replacing its optimistic copy. Ignores duplicates. */
  #insert(thread: Thread, message: Message) {
    if (thread.messages.some((m) => m.id === message.id)) return;
    if (message.nonce) {
      const i = thread.messages.findIndex((m) => m.status && m.nonce === message.nonce);
      if (i >= 0) thread.messages.splice(i, 1);
    }
    let at = thread.messages.length;
    while (at > 0 && (thread.messages[at - 1].status || thread.messages[at - 1].id > message.id)) at--;
    thread.messages.splice(at, 0, message);
  }

  #pending(conversationId: string, nonce: string): ChatMessage | undefined {
    return this.threads[conversationId]?.messages.find((m) => m.status && m.nonce === nonce);
  }

  #thread(conversationId: string): Thread {
    return (this.threads[conversationId] ??= { messages: [], hasMore: false, loaded: false, loading: false, error: null });
  }

  #sort() {
    this.conversations.sort((a, b) => Date.parse(b.lastActivityAt) - Date.parse(a.lastActivityAt));
  }
}

export const chat = new Chat();
