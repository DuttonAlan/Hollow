// Desktop notifications for messages and calls while Hollow isn't focused, and the sound for new messages, unless the
// user wants to be left alone (Do not disturb). Muted conversations stay silent unless a message mentions the user.
// Clicking a notification opens its conversation.
import { goto } from "$app/navigation";
import { isTauri } from "@tauri-apps/api/core";
import { getCurrentWindow } from "@tauri-apps/api/window";
import { onAction, sendNotification } from "@tauri-apps/plugin-notification";
// Imported before subscribing to the gateway, so names are up to date when an event gets here.
import { chat } from "#lib/chat.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { mentions } from "#lib/mentions.ts";
import { messagePreview } from "#lib/preview.ts";
import { session } from "#lib/session.svelte.ts";
import { settings } from "#lib/settings.svelte.ts";
import { playMessageSound } from "#lib/sounds.ts";
import type { Conversation, Message, ReadyData } from "#lib/types.ts";

const MAX_TEXT_LENGTH = 200;

class Notifications {
  /** The newest message by conversation, to find what arrived while disconnected. Null before the first `ready`. */
  #newest: Map<string, string> | null = null;

  constructor() {
    gateway.on<ReadyData>("ready", ({ conversations }) => this.#onReady(conversations));
    gateway.on<Message>("message.created", (message) => this.#onMessage(message));

    if (!isTauri()) return;
    onAction(({ notification }) => {
      const conversationId = notification?.extra.conversationId;
      if (typeof conversationId === "string") void open(conversationId);
    }).catch((e: unknown) => console.warn("[notifications] clicks won't open conversations", e));
  }

  /** The text is the one the ringing call shows in the app. It is shown even when message text is hidden. */
  call(conversationId: string, text: string) {
    const conversation = chat.get(conversationId);
    if (conversation) this.#show(conversation, text);
  }

  reset() {
    this.#newest = null;
  }

  /** One notification per conversation with messages that were missed, however many they are. */
  #onReady(conversations: Conversation[]) {
    const previous = this.#newest;
    this.#newest = new Map(conversations.flatMap((c) => (c.lastMessage ? [[c.id, c.lastMessage.id]] : [])));
    if (!previous) return;
    for (const conversation of conversations) {
      const { id, lastMessage, unreadCount } = conversation;
      if (lastMessage && unreadCount > 0 && lastMessage.id > (previous.get(id) ?? "")) {
        this.#showMessage(conversation, lastMessage);
      }
    }
  }

  #onMessage(message: Message) {
    const newest = this.#newest?.get(message.conversationId) ?? "";
    // `ready` covered it already.
    if (message.id === newest) return;
    if (message.id > newest) this.#newest?.set(message.conversationId, message.id);
    const conversation = chat.get(message.conversationId);
    if (!conversation) return;
    this.#playSound(conversation, message);
    this.#showMessage(conversation, message);
  }

  /** Not for the conversation the user is looking at. */
  #playSound(conversation: Conversation, message: Message) {
    const user = session.user;
    if (!settings.messageSound || !user || message.authorId === user.id || user.availability === "doNotDisturb") return;
    if (conversation.isMuted && !mentions(message.content, user.username)) return;
    if (document.hasFocus() && location.pathname === `/c/${conversation.id}`) return;
    playMessageSound();
  }

  #showMessage(conversation: Conversation, message: Message) {
    const user = session.user;
    if (!user || message.authorId === user.id) return;
    const mentioned = mentions(message.content, user.username);
    const author = chat.users[message.authorId]?.displayName ?? "Someone";
    if (!settings.notificationText) {
      const text = mentioned ? `${author} mentioned you` : `New message${conversation.kind === "group" ? ` from ${author}` : ""}`;
      this.#show(conversation, text, mentioned);
      return;
    }
    const text = messagePreview(message);
    this.#show(conversation, conversation.kind === "group" ? `${author}: ${text}` : text, mentioned);
  }

  #show(conversation: Conversation, text: string, mentioned = false) {
    if (!isTauri() || !settings.notifications || (conversation.isMuted && !mentioned) || document.hasFocus()) return;
    if (session.user?.availability === "doNotDisturb") return;
    const characters = [...text];
    sendNotification({
      title: chat.title(conversation),
      body: characters.length > MAX_TEXT_LENGTH ? `${characters.slice(0, MAX_TEXT_LENGTH).join("")}…` : text,
      extra: { conversationId: conversation.id },
    });
  }
}

async function open(conversationId: string) {
  const appWindow = getCurrentWindow();
  // Closing the window only hides it.
  await appWindow.show();
  await appWindow.unminimize();
  await appWindow.setFocus();
  // It may have been left, or the user signed out, since the notification appeared.
  if (chat.get(conversationId)) await goto(`/c/${conversationId}`);
}

export const notifications = new Notifications();
