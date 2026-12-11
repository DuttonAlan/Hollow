// Conversations and their messages, kept up to date by the gateway.
// Sending is optimistic: the message shows at once and is matched to the server's copy by its nonce.
import { errorMessage } from "#lib/api.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type {
  Attachment,
  Conversation,
  MemberAddedData,
  MemberRemovedData,
  Message,
  MessageDeletedData,
  MessagePage,
  ReactionData,
  ReadyData,
  Reply,
  User,
} from "#lib/types.ts";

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
  /** Messages, edits or deletions may have been missed since it was loaded. */
  stale: boolean;
  error: string | null;
}

const PAGE_SIZE = 50;
/** As much of a message as the server quotes in a reply. */
const REPLY_CONTENT_LENGTH = 200;
/** How many pages to reload at most when catching up after a reconnect. */
const MAX_CATCH_UP_PAGES = 4;

class Chat {
  /** Most recently active first. */
  conversations: Conversation[] = $state([]);
  threads: Record<string, Thread> = $state({});
  /** True once the conversation list has arrived from the server. */
  loaded = $state(false);
  /** Largest file the server accepts, known once connected. */
  maxAttachmentBytes = $state(Infinity);
  /** Everyone seen as a member or author, so messages keep their author's name after they leave a group. */
  users: Record<string, User> = $state({});

  /** Messages deleted while connected, so an answer or event that was already on its way can't bring one back. */
  #deleted = new Set<string>();
  /**
   * Per conversation, the unread messages pushed since the server's last count, and the newest message that count
   * covers. Pushed messages can arrive out of order, so each one is tracked rather than compared with the previous.
   */
  #unread = new Map<string, { countedUpTo: string; pushed: string[] }>();

  constructor() {
    gateway.on<ReadyData>("ready", (data) => this.#onReady(data));
    gateway.on<Conversation>("conversation.created", (c) => this.upsert(c));
    gateway.on<Conversation>("conversation.updated", (c) => this.#onConversationUpdated(c));
    gateway.on<MemberAddedData>("member.added", (data) => this.#onMemberAdded(data));
    gateway.on<MemberRemovedData>("member.removed", (data) => this.#onMemberRemoved(data));
    gateway.on<Message>("message.created", (m) => this.#receive(m));
    gateway.on<Message>("message.updated", (m) => this.#onMessageUpdated(m));
    gateway.on<MessageDeletedData>("message.deleted", (data) => this.#onMessageDeleted(data));
    gateway.on<ReactionData>("reaction.added", (data) => this.#applyReaction(data, true));
    gateway.on<ReactionData>("reaction.removed", (data) => this.#applyReaction(data, false));
    gateway.on<User>("user.updated", (user) => this.#onUserUpdated(user));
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

  /** Whose avatar stands for the conversation: the group's own, or the other person's. */
  avatarId(conversation: Conversation): string {
    return conversation.kind === "group" ? conversation.id : (this.partner(conversation)?.id ?? conversation.id);
  }

  isOwner(conversation: Conversation): boolean {
    return !!session.user && conversation.ownerId === session.user.id;
  }

  upsert(conversation: Conversation) {
    this.#remember(conversation.members);
    this.#addPushedUnread(conversation);
    const i = this.conversations.findIndex((c) => c.id === conversation.id);
    if (i >= 0) this.conversations[i] = conversation;
    else this.conversations.push(conversation);
    this.#sort();
  }

  /** The direct conversation with a user, if there is one already. */
  directWith(userId: string): Conversation | undefined {
    return this.conversations.find((c) => c.kind === "direct" && this.partner(c)?.id === userId);
  }

  /** Opens (or creates) the direct conversation with a user and returns its ID. */
  async openDirect(userId: string): Promise<string> {
    const existing = this.directWith(userId);
    if (existing) return existing.id;
    const conversation = await session.api<Conversation>("/conversations/direct", { method: "POST", body: { userId } });
    this.upsert(conversation);
    return conversation.id;
  }

  /** Creates a group owned by the signed-in user and returns its ID. */
  async createGroup(name: string, memberIds: string[]): Promise<string> {
    const conversation = await session.api<Conversation>("/conversations/group", {
      method: "POST",
      body: { name, memberIds },
    });
    this.upsert(conversation);
    return conversation.id;
  }

  async rename(conversationId: string, name: string) {
    this.#onConversationUpdated(
      await session.api<Conversation>(`/conversations/${conversationId}`, { method: "PATCH", body: { name } }),
    );
  }

  /** Owner only. The square is in the picture's pixels. */
  async setGroupAvatar(conversationId: string, file: File, crop: { x: number; y: number; size: number }) {
    this.#onConversationUpdated(
      await session.upload<Conversation>(`/conversations/${conversationId}/avatar`, file, {
        method: "PUT",
        fields: { cropX: `${crop.x}`, cropY: `${crop.y}`, cropSize: `${crop.size}` },
      }),
    );
  }

  async removeGroupAvatar(conversationId: string) {
    this.#onConversationUpdated(
      await session.api<Conversation>(`/conversations/${conversationId}/avatar`, { method: "DELETE" }),
    );
  }

  async addMember(conversationId: string, userId: string) {
    this.#onConversationUpdated(
      await session.api<Conversation>(`/conversations/${conversationId}/members`, {
        method: "POST",
        body: { memberIds: [userId] },
      }),
    );
  }

  /** Removes a member, or leaves the group when it's the signed-in user. */
  async removeMember(conversationId: string, userId: string) {
    await session.api(`/conversations/${conversationId}/members/${userId}`, { method: "DELETE" });
    this.#onMemberRemoved({ conversationId, userId });
  }

  /** Marks everything in the conversation as read, here at once and then on the server. */
  markRead(conversationId: string) {
    const conversation = this.get(conversationId);
    if (!conversation?.lastMessage || conversation.unreadCount === 0) return;
    this.#clearUnread(conversation);
    session
      .api(`/conversations/${conversationId}/read`, { method: "POST", body: { messageId: conversation.lastMessage.id } })
      .catch((e: unknown) => console.warn("[chat] could not mark as read", e));
  }

  /** Marks every conversation as read, here at once and then on the server. */
  markAllRead() {
    const unread = this.conversations.filter((c) => c.unreadCount > 0);
    if (unread.length === 0) return;
    for (const conversation of unread) this.#clearUnread(conversation);
    session
      .api("/conversations/read", { method: "POST" })
      .catch((e: unknown) => console.warn("[chat] could not mark all as read", e));
  }

  /** Turns notifications for the conversation off or on, here at once and then on the user's other devices. */
  async setMuted(conversationId: string, muted: boolean) {
    const apply = (isMuted: boolean) => {
      const conversation = this.get(conversationId);
      if (conversation) conversation.isMuted = isMuted;
    };
    apply(muted);
    try {
      await session.api(`/conversations/${conversationId}/mute`, { method: "POST", body: { muted } });
    } catch (e) {
      console.warn("[chat] could not change notifications", e);
      apply(!muted);
    }
  }

  /** Removes the conversation from the list or puts it back, here at once and then on the user's other devices. */
  async setHidden(conversationId: string, hidden: boolean) {
    const apply = (isHidden: boolean) => {
      const conversation = this.get(conversationId);
      if (conversation) conversation.isHidden = isHidden;
    };
    apply(hidden);
    try {
      await session.api(`/conversations/${conversationId}/hide`, { method: "POST", body: { hidden } });
    } catch (e) {
      console.warn("[chat] could not change whether the conversation is listed", e);
      apply(!hidden);
    }
  }

  async editMessage(messageId: string, content: string) {
    this.#onMessageUpdated(await session.api<Message>(`/messages/${messageId}`, { method: "PATCH", body: { content } }));
  }

  async deleteMessage(message: Message) {
    await session.api(`/messages/${message.id}`, { method: "DELETE" });
    this.#onMessageDeleted(message);
  }

  hasReacted(message: Message, emoji: string): boolean {
    return message.reactions.some((r) => r.userId === session.user?.id && r.emoji === emoji);
  }

  /** Adds the signed-in user's reaction, or removes it if it's there: here at once and then on the server. */
  async toggleReaction(message: Message, emoji: string) {
    const userId = session.user?.id;
    if (!userId) return;
    const add = !this.hasReacted(message, emoji);
    const data = { conversationId: message.conversationId, messageId: message.id, userId, emoji };
    this.#applyReaction(data, add);
    try {
      await session.api(`/messages/${message.id}/reactions/${encodeURIComponent(emoji)}`, {
        method: add ? "PUT" : "DELETE",
      });
    } catch (e) {
      console.warn("[chat] could not change the reaction", e);
      this.#applyReaction(data, !add);
    }
  }

  /**
   * Loads older pages until the message is in the thread, for jumping to a message that a reply quotes. Returns
   * false if it doesn't exist (anymore).
   */
  async loadUntil(conversationId: string, messageId: string): Promise<boolean> {
    const has = () => !!this.threads[conversationId]?.messages.some((m) => m.id === messageId);
    while (!has()) {
      const thread = this.threads[conversationId];
      const oldest = thread?.messages.find((m) => !m.status)?.id;
      // IDs grow with time, so once the oldest loaded message is older, it isn't coming.
      if (!thread?.hasMore || !oldest || oldest < messageId) break;
      await this.loadOlder(conversationId);
      if (thread.error || thread.messages.find((m) => !m.status)?.id === oldest) break;
    }
    return has();
  }

  /**
   * Loads the newest page. If messages are loaded already, reloads back to the oldest of them, which also picks
   * up edits and deletions missed while disconnected. Beyond a few pages, older messages are dropped instead and
   * load again on scrolling up.
   */
  async loadLatest(conversationId: string) {
    const thread = this.#thread(conversationId);
    if (thread.loading) return;
    thread.loading = true;
    thread.stale = false;
    thread.error = null;
    try {
      const known = new Set(thread.messages.filter((m) => !m.status).map((m) => m.id));
      const oldestKnown = thread.messages.find((m) => !m.status)?.id;
      let fetched: Message[] = [];
      let hasMore = true;
      for (let i = 0; i < MAX_CATCH_UP_PAGES && hasMore; i++) {
        const page = await this.#fetchPage(conversationId, fetched[0]?.id);
        fetched = [...page.messages, ...fetched];
        hasMore = page.hasMore;
        if (!oldestKnown || fetched[0]?.id <= oldestKnown) break;
      }

      // Keep what isn't on the server yet and what arrived through the gateway in the meantime.
      const arrived = thread.messages.filter((m) => m.status || !known.has(m.id));
      thread.messages = fetched.filter((m) => !this.#deleted.has(m.id));
      for (const message of arrived) {
        if (message.status) thread.messages.push(message);
        else this.#insert(thread, message);
      }
      thread.hasMore = hasMore;
      thread.loaded = true;
    } catch (e) {
      thread.error = errorMessage(e);
    }
    thread.loading = false;
    // The gateway reconnected while this was loading.
    if (thread.stale) void this.loadLatest(conversationId);
    else thread.stale = !!thread.error;
  }

  async loadOlder(conversationId: string) {
    const thread = this.threads[conversationId];
    const oldest = thread?.messages.find((m) => !m.status);
    if (!thread?.loaded || !thread.hasMore || thread.loading || !oldest) return;
    thread.loading = true;
    try {
      const page = await this.#fetchPage(conversationId, oldest.id);
      thread.messages = [...page.messages.filter((m) => !this.#deleted.has(m.id)), ...thread.messages];
      thread.hasMore = page.hasMore;
    } catch (e) {
      thread.error = errorMessage(e);
    } finally {
      thread.loading = false;
      if (thread.stale) void this.loadLatest(conversationId);
    }
  }

  /** The attachments are uploaded already. */
  send(conversationId: string, content: string, attachments: Attachment[] = [], replyTo: Message | null = null) {
    const user = session.user;
    if (!user) return;
    const nonce = crypto.randomUUID();
    this.#thread(conversationId).messages.push({
      id: `local-${nonce}`,
      conversationId,
      authorId: user.id,
      content,
      attachments,
      replyTo: replyTo && quote(replyTo),
      reactions: [],
      createdAt: new Date().toISOString(),
      editedAt: null,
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
    this.users = {};
    this.#deleted.clear();
    this.#unread.clear();
    this.loaded = false;
  }

  async #fetchPage(conversationId: string, before?: string): Promise<MessagePage> {
    const cursor = before ? `&before=${before}` : "";
    const page = await session.api<MessagePage>(
      `/conversations/${conversationId}/messages?limit=${PAGE_SIZE}${cursor}`,
    );
    this.#remember(page.authors);
    return page;
  }

  async #post(conversationId: string, nonce: string) {
    const pending = this.#pending(conversationId, nonce);
    if (!pending) return;
    const { content, attachments, replyTo } = pending;
    try {
      const message = await session.api<Message>(`/conversations/${conversationId}/messages`, {
        method: "POST",
        body: { content, nonce, attachmentIds: attachments.map((a) => a.id), replyToId: replyTo?.id },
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
    this.maxAttachmentBytes = data.maxAttachmentBytes;
    this.#setConversations(data.conversations);
    this.loaded = true;
    // Catch up on anything missed while disconnected.
    for (const [id, thread] of Object.entries(this.threads)) {
      if (!this.get(id)) {
        delete this.threads[id];
        continue;
      }
      thread.stale = true;
      void this.loadLatest(id);
    }
  }

  #setConversations(conversations: Conversation[]) {
    this.#unread.clear();
    for (const conversation of conversations) {
      this.#remember(conversation.members);
      this.#addPushedUnread(conversation);
    }
    this.conversations = conversations;
    this.#sort();
  }

  #onConversationUpdated(conversation: Conversation) {
    const known = this.get(conversation.id);
    if (!known) return;
    // A message sent at the same moment can overtake this event. Keep the newer message then.
    const last = known.lastMessage;
    const overtaken =
      !!last && !this.#deleted.has(last.id) && (!conversation.lastMessage || last.id > conversation.lastMessage.id);
    this.upsert(conversation);
    const updated = this.get(conversation.id);
    if (overtaken && updated) {
      updated.lastMessage = last;
      updated.lastActivityAt = known.lastActivityAt;
      this.#sort();
    }
  }

  #onMemberAdded({ conversationId, member }: MemberAddedData) {
    this.#remember([member]);
    const conversation = this.get(conversationId);
    if (conversation && !conversation.members.some((m) => m.id === member.id)) conversation.members.push(member);
  }

  #onMemberRemoved({ conversationId, userId }: MemberRemovedData) {
    if (userId === session.user?.id) {
      this.conversations = this.conversations.filter((c) => c.id !== conversationId);
      delete this.threads[conversationId];
      return;
    }
    const conversation = this.get(conversationId);
    if (conversation) conversation.members = conversation.members.filter((m) => m.id !== userId);
  }

  /** Names and pictures show in conversations, so their copies of the user change too. */
  #onUserUpdated(user: User) {
    if (this.users[user.id]) this.users[user.id] = user;
    for (const conversation of this.conversations) {
      const i = conversation.members.findIndex((m) => m.id === user.id);
      if (i >= 0) conversation.members[i] = user;
    }
  }

  #onMessageUpdated({ id, conversationId, content, editedAt }: Message) {
    const copies = [this.get(conversationId)?.lastMessage, this.threads[conversationId]?.messages.find((m) => m.id === id)];
    for (const message of copies) {
      if (message?.id === id) Object.assign(message, { content, editedAt });
    }
    for (const reply of this.#repliesTo(conversationId, id)) reply.replyTo!.content = quotedText(content);
  }

  /** Only the thread changes here: the server sends the conversation's new last message and unread count right after. */
  #onMessageDeleted({ id, conversationId }: MessageDeletedData) {
    this.#deleted.add(id);
    const thread = this.threads[conversationId];
    if (thread) thread.messages = thread.messages.filter((m) => m.id !== id);
    for (const reply of this.#repliesTo(conversationId, id)) reply.replyTo = null;
  }

  #repliesTo(conversationId: string, id: string): ChatMessage[] {
    return this.threads[conversationId]?.messages.filter((m) => m.replyTo?.id === id) ?? [];
  }

  /** Adding one that is there or removing one that isn't changes nothing, so echoes of the user's own are harmless. */
  #applyReaction({ conversationId, messageId, userId, emoji }: ReactionData, added: boolean) {
    const message = this.threads[conversationId]?.messages.find((m) => m.id === messageId);
    if (!message) return;
    const i = message.reactions.findIndex((r) => r.userId === userId && r.emoji === emoji);
    if (added && i < 0) message.reactions.push({ userId, emoji });
    else if (!added && i >= 0) message.reactions.splice(i, 1);
  }

  #receive(message: Message) {
    if (this.#deleted.has(message.id)) return;
    const conversation = this.get(message.conversationId);
    if (!conversation) {
      // Not known yet (e.g. created while this client was reconnecting).
      session
        .api<Conversation[]>("/conversations")
        .then((list) => this.#setConversations(list))
        .catch((e: unknown) => console.warn("[chat] could not load conversations", e));
    } else {
      const isNewest = !conversation.lastMessage || message.id > conversation.lastMessage.id;
      if (message.authorId !== session.user?.id) {
        const unread = this.#unread.get(conversation.id);
        if (unread && message.id > unread.countedUpTo && !unread.pushed.includes(message.id)) {
          unread.pushed.push(message.id);
          conversation.unreadCount++;
        }
      } else if (isNewest) {
        // Sending a message also marks everything before it as read.
        this.#clearUnread(conversation);
      }
      if (isNewest) {
        // The server shows hidden conversations again with every message.
        conversation.isHidden = false;
        conversation.lastMessage = message;
        conversation.lastActivityAt = message.createdAt;
        this.#sort();
      }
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
    // Read it back after adding it: only the copy in the state is reactive, not the object literal.
    this.threads[conversationId] ??= { messages: [], hasMore: false, loaded: false, loading: false, stale: false, error: null };
    return this.threads[conversationId];
  }

  /** Completes the count in a conversation from the server with messages pushed that it doesn't cover yet. */
  #addPushedUnread(conversation: Conversation) {
    const countedUpTo = conversation.lastMessage?.id ?? "";
    const known = this.#unread.get(conversation.id)?.pushed ?? [];
    const pushed = known.filter((id) => id > countedUpTo && !this.#deleted.has(id));
    this.#unread.set(conversation.id, { countedUpTo, pushed });
    conversation.unreadCount += pushed.length;
  }

  #clearUnread(conversation: Conversation) {
    conversation.unreadCount = 0;
    const unread = this.#unread.get(conversation.id);
    if (unread) unread.pushed = [];
  }

  #remember(users: User[]) {
    for (const user of users) this.users[user.id] = user;
  }

  #sort() {
    this.conversations.sort((a, b) => Date.parse(b.lastActivityAt) - Date.parse(a.lastActivityAt));
  }
}

export const chat = new Chat();

function quote(message: Message): Reply {
  return {
    id: message.id,
    authorId: message.authorId,
    content: quotedText(message.content),
    attachmentCount: message.attachments.length,
  };
}

/** Cut by code points, as the server does, so an emoji is never split. */
function quotedText(content: string): string {
  return [...content].slice(0, REPLY_CONTENT_LENGTH).join("");
}
