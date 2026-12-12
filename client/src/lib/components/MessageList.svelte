<script lang="ts">
  import { tick, untrack } from "svelte";
  import { chat, type ChatMessage } from "#lib/chat.svelte.ts";
  import { customEmoji } from "#lib/customEmoji.svelte.ts";
  import { isOnlyEmoji } from "#lib/emoji.svelte.ts";
  import { find } from "#lib/find.svelte.ts";
  import { formatDay, formatFullTime, formatTime, sameDay } from "#lib/format.ts";
  import { renderMarkdown } from "#lib/markdown.ts";
  import { mentions, resolveMention } from "#lib/mentions.ts";
  import { people } from "#lib/people.svelte.ts";
  import { pins } from "#lib/pins.svelte.ts";
  import { replyPreview } from "#lib/preview.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { replies } from "#lib/replies.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { isImage, type Conversation, type ImageAttachment } from "#lib/types.ts";
  import AttachmentImage from "./AttachmentImage.svelte";
  import Avatar from "./Avatar.svelte";
  import ConfirmDialog from "./ConfirmDialog.svelte";
  import ContextMenu, { type MenuItem } from "./ContextMenu.svelte";
  import EmojiPicker from "./EmojiPicker.svelte";
  import FileCard from "./FileCard.svelte";
  import Icon from "./Icon.svelte";
  import Lightbox from "./Lightbox.svelte";
  import MessageEditor from "./MessageEditor.svelte";
  import Reactions from "./Reactions.svelte";

  let { conversation }: { conversation: Conversation } = $props();

  /** Messages from one sender in a row on the same day, each at most this long after the previous one, share a header. */
  const GROUP_GAP_MS = 5 * 60_000;
  /** Start loading older messages this close to the top, and newer ones this close to the bottom. */
  const LOAD_MORE_PX = 400;
  /** How long a message that was jumped to stays marked. */
  const FLASH_MS = 2000;

  let scroller: HTMLDivElement;
  let atBottom = $state(true);
  let windowFocused = $state(document.hasFocus());

  let menu = $state<{ message: ChatMessage; x: number; y: number } | null>(null);
  let editingId = $state<string | null>(null);
  let deleting = $state<ChatMessage | null>(null);
  let confirmingDelete = $state(false);
  let viewing = $state<ImageAttachment | null>(null);
  /** The message to react to, and what to show the emoji next to. */
  let reactingTo = $state<{ message: ChatMessage; anchor: DOMRect } | null>(null);
  /** The message that was jumped to from a reply, a search or a pin. */
  let flashId = $state<string | null>(null);

  const thread = $derived(chat.threads[conversation.id]);

  const groups = $derived.by(() => {
    const result: { authorId: string; messages: ChatMessage[]; startsDay: boolean }[] = [];
    let previous: ChatMessage | undefined;
    for (const message of thread?.messages ?? []) {
      const startsDay = !previous || !sameDay(new Date(message.createdAt), new Date(previous.createdAt));
      const sameGroup =
        previous &&
        !startsDay &&
        previous.authorId === message.authorId &&
        Date.parse(message.createdAt) - Date.parse(previous.createdAt) < GROUP_GAP_MS;
      if (sameGroup) result[result.length - 1].messages.push(message);
      else result.push({ authorId: message.authorId, messages: [message], startsDay });
      previous = message;
    }
    return result;
  });

  $effect(() => {
    const { id } = conversation;
    // Untracked, so a failed load isn't repeated by its own state changes.
    untrack(() => {
      // Jumping to a message loads around it instead.
      if (find.target?.conversationId === id) return;
      const thread = chat.threads[id];
      // Opening the conversation again shows the newest messages, also when it was left further back.
      if (!thread?.loaded || thread.stale || thread.hasNewer) void chat.loadLatest(id);
    });
  });

  // A search result or pin was opened.
  $effect(() => {
    const target = find.target;
    if (target?.conversationId !== conversation.id) return;
    untrack(() => {
      find.target = null;
      void jumpTo(target.messageId);
    });
  });

  // Keep the view pinned to the newest message when it was there already, or when we just sent one.
  $effect.pre(() => {
    const last = thread?.messages.at(-1);
    void thread?.messages.length;
    // Only at the newest message: further back, newer pages are added below without moving the view.
    const follow =
      untrack(() => atBottom && !thread?.hasNewer) || (last?.status === "sending" && last.authorId === session.user?.id);
    void tick().then(() => {
      if (follow && scroller) scroller.scrollTop = scroller.scrollHeight;
      void fillViewport();
    });
  });

  // Seen means: the newest message is on screen in the focused window.
  $effect(() => {
    if (windowFocused && atBottom && thread?.loaded && !thread.hasNewer && conversation.unreadCount > 0) {
      chat.markRead(conversation.id);
    }
  });

  function onscroll() {
    const below = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight;
    atBottom = below < 32;
    if (scroller.scrollTop < LOAD_MORE_PX) void loadOlder();
    if (below < LOAD_MORE_PX) void loadNewer();
  }

  /** Prepends older messages without moving what's on screen. */
  async function loadOlder() {
    if (!thread?.hasMore || thread.loading) return;
    const before = scroller.scrollHeight;
    await chat.loadOlder(conversation.id);
    await tick();
    scroller.scrollTop += scroller.scrollHeight - before;
  }

  /** Appends newer messages, when the thread doesn't reach the newest. They go below, so the view stays. */
  async function loadNewer() {
    if (!thread?.hasNewer || thread.loading) return;
    await chat.loadNewer(conversation.id);
  }

  /** If the messages don't fill the view yet, there's nothing to scroll: load more right away. */
  async function fillViewport() {
    if (!scroller || !thread?.loaded || thread.loading || scroller.scrollHeight > scroller.clientHeight) return;
    if (thread.hasMore) await loadOlder();
    else if (thread.hasNewer) await loadNewer();
  }

  /** Back to the newest messages, from further back. */
  async function jumpToPresent() {
    atBottom = true;
    await chat.loadLatest(conversation.id);
    await tick();
    scroller.scrollTop = scroller.scrollHeight;
  }

  function authorName(authorId: string) {
    return chat.users[authorId]?.displayName ?? people.get(authorId)?.displayName ?? "Unknown";
  }

  /** Sent, and not being edited: it can be answered and reacted to. */
  function isSettled(message: ChatMessage) {
    return !message.status && editingId !== message.id;
  }

  function canChange(message: ChatMessage) {
    return message.authorId === session.user?.id && isSettled(message);
  }

  function mentionsMe(message: ChatMessage) {
    const me = session.user;
    return !!me && message.authorId !== me.id && mentions(message.content, me.username);
  }

  function oncontextmenu(e: MouseEvent, message: ChatMessage) {
    // Selected text and links keep the system menu, e.g. for copying.
    const onLink = e.target instanceof Element && e.target.closest("a");
    if (!isSettled(message) || onLink || !getSelection()?.isCollapsed) return;
    e.preventDefault();
    menu = { message, x: e.clientX, y: e.clientY };
  }

  function menuItems(message: ChatMessage, x: number, y: number): MenuItem[] {
    const items: MenuItem[] = [
      { label: "Reply", icon: "reply", action: () => replies.start(message) },
      { label: "Add reaction", icon: "emoji", action: () => (reactingTo = { message, anchor: new DOMRect(x, y) }) },
      message.pin
        ? { label: "Unpin", icon: "pin", action: () => pins.set(message, false) }
        : { label: "Pin to conversation", icon: "pin", action: () => pins.set(message, true) },
    ];
    if (!canChange(message)) return items;
    return [
      ...items,
      { label: "Edit", icon: "edit", action: () => (editingId = message.id), separated: true },
      {
        label: "Delete",
        icon: "trash",
        action: () => {
          deleting = message;
          confirmingDelete = true;
        },
      },
    ];
  }

  /** Picking an emoji the user reacted with already keeps it. */
  function isCustomEmoji(name: string): boolean {
    return !!customEmoji.byName(name);
  }

  function resolveEmoji(name: string) {
    const emoji = customEmoji.byName(name);
    return emoji && { url: customEmoji.url(emoji) };
  }

  function react(message: ChatMessage, emoji: string) {
    if (!chat.hasReacted(message, emoji)) void chat.toggleReaction(message, emoji);
  }

  /** Scrolls to the message, loading the messages around it if it isn't loaded. */
  async function jumpTo(messageId: string) {
    // Loading other messages mustn't pull the view back to the newest.
    atBottom = false;
    const found = await chat.show(conversation.id, messageId);
    await tick();
    const element = found && scroller.querySelector(`[data-message-id="${messageId}"]`);
    if (element) {
      element.scrollIntoView({ block: "center" });
      flashId = messageId;
      setTimeout(() => {
        if (flashId === messageId) flashId = null;
      }, FLASH_MS);
    }
    onscroll();
  }

  /** Mentions open the person's card. */
  function onmarkdownclick(e: MouseEvent) {
    const mention = e.target instanceof Element ? e.target.closest<HTMLElement>(".mention") : null;
    if (mention?.dataset.userId) profileCard.open(mention.dataset.userId, e, mention);
  }

  function openMenu(e: MouseEvent, message: ChatMessage) {
    const { left, bottom } = (e.currentTarget as HTMLElement).getBoundingClientRect();
    menu = { message, x: left, y: bottom };
  }
</script>

<svelte:window onfocus={() => (windowFocused = true)} onblur={() => (windowFocused = false)} />

<div class="scroller" bind:this={scroller} {onscroll}>
  <div class="log" role="log" aria-live="polite" aria-label="Messages">
    {#if thread?.loaded && !thread.hasMore}
      <div class="start">
        <Avatar id={chat.avatarId(conversation)} name={chat.title(conversation)} group={conversation.kind === "group"} />
        <p>
          This is the beginning of {conversation.kind === "group" ? "" : "your conversation with "}<strong
            >{chat.title(conversation)}</strong
          >.
        </p>
      </div>
    {:else if thread?.loading}
      <p class="note">Loading…</p>
    {/if}

    {#if thread?.error}
      <p class="note error">
        {thread.error}
        <button class="link" onclick={() => chat.loadLatest(conversation.id)}>Try again</button>
      </p>
    {/if}

    {#each groups as group (group.messages[0].id)}
      {#if group.startsDay}<div class="day">{formatDay(group.messages[0].createdAt)}</div>{/if}
      <article class="group">
        <button
          class="face"
          onclick={(e) => profileCard.open(group.authorId, e)}
          aria-label="Profile of {authorName(group.authorId)}"
          tabindex="-1"><Avatar id={group.authorId} name={authorName(group.authorId)} /></button
        >
        <div class="body">
          <header>
            <button class="author" onclick={(e) => profileCard.open(group.authorId, e)}>{authorName(group.authorId)}</button>
            <time datetime={group.messages[0].createdAt} title={formatFullTime(group.messages[0].createdAt)}>
              {formatTime(group.messages[0].createdAt)}
            </time>
          </header>
          {#each group.messages as message (message.id)}
            <!-- The menu is also behind the button, for keyboards. -->
            <!-- svelte-ignore a11y_no_static_element_interactions -->
            <div
              class="message"
              class:sending={message.status === "sending"}
              class:mentioned={mentionsMe(message)}
              class:flash={flashId === message.id}
              data-message-id={message.id}
              title={formatFullTime(message.createdAt)}
              oncontextmenu={(e) => oncontextmenu(e, message)}
            >
              {#if message.pin}
                <span class="pin">
                  <Icon name="pin" size={16} />
                  Pinned by {message.pin.userId === session.user?.id ? "you" : authorName(message.pin.userId)}
                </span>
              {/if}
              {#if message.replyTo}
                {@const reply = message.replyTo}
                <button class="quote" onclick={() => jumpTo(reply.id)} title="Go to the message">
                  <Icon name="reply" size={16} />
                  <span class="quote-author">{authorName(reply.authorId)}</span>
                  <span class="quote-text">{replyPreview(reply)}</span>
                </button>
              {/if}
              {#if editingId === message.id}
                <MessageEditor {message} onclose={() => (editingId = null)} />
              {:else}
                {#if message.content}
                  <!-- Mentions are also reachable through the author's name and the members list. -->
                  <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
                  <div class="markdown" class:jumbo={isOnlyEmoji(message.content, 3, isCustomEmoji)} onclick={onmarkdownclick}>
                    {@html renderMarkdown(message.content, { resolveMention, resolveEmoji })}
                  </div>
                {/if}
                {#if message.editedAt}
                  <span class="edited" title="Edited {formatFullTime(message.editedAt)}">edited</span>
                {/if}
              {/if}
              {#if message.attachments.some(isImage)}
                <div class="images">
                  {#each message.attachments.filter(isImage) as image (image.id)}
                    <AttachmentImage {image} onopen={() => (viewing = image)} />
                  {/each}
                </div>
              {/if}
              {#each message.attachments.filter((a) => !isImage(a)) as file (file.id)}
                <div class="file"><FileCard {file} /></div>
              {/each}
              <Reactions {message} onadd={(anchor) => (reactingTo = { message, anchor })} />
              {#if isSettled(message)}
                <div
                  class="tools"
                  class:open={menu?.message.id === message.id || reactingTo?.message.id === message.id}
                >
                  <button
                    onclick={(e) => (reactingTo = { message, anchor: e.currentTarget.getBoundingClientRect() })}
                    aria-label="Add reaction"
                    title="Add reaction"><Icon name="emoji" size={16} /></button
                  >
                  <button onclick={() => replies.start(message)} aria-label="Reply" title="Reply">
                    <Icon name="reply" size={16} />
                  </button>
                  <button
                    onclick={(e) => openMenu(e, message)}
                    aria-label="Message options"
                    title="More"
                    aria-haspopup="menu"><Icon name="more" size={16} /></button
                  >
                </div>
              {/if}
              {#if message.status === "failed"}
                <p class="failed">
                  Not sent.
                  <button class="link" onclick={() => chat.retry(conversation.id, message.nonce!)}>Retry</button>
                  <button class="link" onclick={() => chat.discard(conversation.id, message.nonce!)}>Discard</button>
                </p>
              {/if}
            </div>
          {/each}
        </div>
      </article>
    {/each}

    {#if thread?.hasNewer}<p class="note">Loading…</p>{/if}
  </div>
</div>

{#if thread?.hasNewer}
  <div class="back">
    <span>You're viewing older messages.</span>
    <button class="link" onclick={jumpToPresent}>Jump to the newest</button>
  </div>
{/if}

{#if menu}
  {@const { message, x, y } = menu}
  <ContextMenu {x} {y} onclose={() => (menu = null)} items={menuItems(message, x, y)} />
{/if}

{#if reactingTo}
  {@const { message, anchor } = reactingTo}
  <EmojiPicker
    {anchor}
    label="Add reaction"
    onpick={(emoji) => react(message, emoji)}
    onclose={() => (reactingTo = null)}
  />
{/if}

{#if viewing}
  <Lightbox image={viewing} onclose={() => (viewing = null)} />
{/if}

<ConfirmDialog
  bind:open={confirmingDelete}
  title="Delete message?"
  text="It will be gone for everyone in this conversation. This can't be undone."
  action="Delete"
  onconfirm={async () => {
    if (deleting) await chat.deleteMessage(deleting);
  }}
/>

<style>
  .scroller {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    /* Positions are kept by hand when older messages are prepended; browser anchoring would double it. */
    overflow-anchor: none;
  }

  .log {
    display: flex;
    flex-direction: column;
    justify-content: flex-end;
    min-height: 100%;
    padding: var(--space-16) var(--space-24);
  }

  .back {
    display: flex;
    align-items: center;
    justify-content: space-between;
    flex-shrink: 0;
    gap: var(--space-16);
    margin: 0 var(--space-24);
    padding: var(--space-8) var(--space-16);
    border-radius: var(--radius-sm);
    background: var(--accent-soft);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .pin {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .start {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    padding: var(--space-24) var(--space-8) var(--space-16);
    color: var(--text-2);
  }

  .start strong {
    color: var(--text);
    font-weight: 600;
  }

  .note {
    padding: var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .error,
  .failed {
    color: var(--bad);
  }

  .day {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-8) 0;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .day::before,
  .day::after {
    content: "";
    flex: 1;
    height: 1px;
    background: var(--line);
  }

  .group {
    display: flex;
    gap: var(--space-16);
    padding: var(--space-8);
    border-radius: var(--radius-sm);
  }

  .group:hover {
    background: var(--hover);
  }

  .body {
    flex: 1;
    min-width: 0;
  }

  header {
    display: flex;
    align-items: baseline;
    gap: var(--space-8);
  }

  .face,
  .author {
    height: auto;
    padding: 0;
    border: none;
    background: none;
  }

  .face {
    display: flex;
    align-self: flex-start;
    border-radius: 50%;
  }

  .author {
    font-weight: 600;
  }

  .author:hover {
    text-decoration: underline;
  }

  time {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .message {
    position: relative;
    overflow-wrap: anywhere;
  }

  .images {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-start;
    gap: var(--space-8);
  }

  .images,
  .file,
  .message:has(.images, .file) + .message {
    margin-top: var(--space-8);
  }

  .edited {
    display: block;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .tools {
    position: absolute;
    top: calc(-1 * var(--space-16));
    right: 0;
    z-index: 1;
    display: flex;
    border: 1px solid var(--line-strong);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    opacity: 0;
  }

  .tools button {
    display: flex;
    align-items: center;
    justify-content: center;
    width: var(--space-32);
    height: var(--space-32);
    padding: 0;
    border: none;
    background: none;
    color: var(--text-2);
  }

  .tools button:hover {
    background: var(--hover);
    color: var(--text);
  }

  .message:hover .tools,
  .tools:focus-within,
  .tools.open {
    opacity: 1;
  }

  /* Marked to the edges of the group, a little past the text. */
  .mentioned,
  .flash {
    margin: 0 calc(-1 * var(--space-8));
    padding: 0 var(--space-8);
    border-radius: 4px;
    background: var(--accent-soft);
  }

  .mentioned {
    box-shadow: inset 2px 0 var(--accent);
  }

  .quote {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    max-width: 100%;
    height: auto;
    padding: 0;
    border: none;
    background: none;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    text-align: left;
  }

  .quote-author {
    flex-shrink: 0;
    font-weight: 600;
  }

  .quote-text {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .quote:hover .quote-text {
    color: var(--text);
  }

  .markdown.jumbo {
    font-size: var(--font-size-emoji);
    line-height: var(--line-height-emoji);
  }

  .sending {
    color: var(--text-2);
  }

  .failed {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  button.link {
    height: auto;
    padding: 0;
    border: none;
    background: none;
    color: var(--accent);
    font-size: inherit;
    line-height: inherit;
  }

  button.link:hover {
    text-decoration: underline;
  }

  /* Rendered markdown. */
  .markdown :global(.mention) {
    padding: 0 2px;
    border-radius: 4px;
    background: var(--accent-soft);
    color: var(--accent);
    font-weight: 500;
    cursor: pointer;
  }

  .markdown :global(.mention:hover) {
    text-decoration: underline;
  }

  .markdown :global(.custom-emoji) {
    display: inline-block;
    width: auto;
    min-width: 1.375em;
    height: 1.375em;
    max-width: 4em;
    object-fit: contain;
    vertical-align: -0.3em;
  }

  .markdown :global(p) {
    margin: 0;
  }

  .markdown :global(p + p),
  .markdown :global(ul),
  .markdown :global(ol),
  .markdown :global(pre),
  .markdown :global(blockquote) {
    margin: var(--space-4) 0 0;
  }

  .markdown :global(ul),
  .markdown :global(ol) {
    padding-left: var(--space-24);
  }

  .markdown :global(code) {
    padding: 0 var(--space-4);
    border-radius: 4px;
    background: var(--surface-2);
    font-size: 0.875em;
  }

  .markdown :global(pre) {
    padding: var(--space-8) var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--bg);
    overflow-x: auto;
  }

  .markdown :global(pre code) {
    padding: 0;
    background: none;
  }

  .markdown :global(blockquote) {
    padding-left: var(--space-16);
    border-left: 4px solid var(--line-strong);
    color: var(--text-2);
  }
</style>
