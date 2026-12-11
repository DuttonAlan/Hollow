<script lang="ts">
  import { tick, untrack } from "svelte";
  import { chat, type ChatMessage } from "#lib/chat.svelte.ts";
  import { formatDay, formatFullTime, formatTime, sameDay } from "#lib/format.ts";
  import { renderMarkdown } from "#lib/markdown.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { isImage, type Conversation, type ImageAttachment } from "#lib/types.ts";
  import AttachmentImage from "./AttachmentImage.svelte";
  import Avatar from "./Avatar.svelte";
  import ConfirmDialog from "./ConfirmDialog.svelte";
  import ContextMenu from "./ContextMenu.svelte";
  import FileCard from "./FileCard.svelte";
  import Icon from "./Icon.svelte";
  import Lightbox from "./Lightbox.svelte";
  import MessageEditor from "./MessageEditor.svelte";

  let { conversation }: { conversation: Conversation } = $props();

  /** Messages from one sender in a row on the same day, each at most this long after the previous one, share a header. */
  const GROUP_GAP_MS = 5 * 60_000;
  /** Start loading older messages this close to the top. */
  const LOAD_OLDER_PX = 400;

  let scroller: HTMLDivElement;
  let atBottom = $state(true);
  let windowFocused = $state(document.hasFocus());

  let menu = $state<{ message: ChatMessage; x: number; y: number } | null>(null);
  let editingId = $state<string | null>(null);
  let deleting = $state<ChatMessage | null>(null);
  let confirmingDelete = $state(false);
  let viewing = $state<ImageAttachment | null>(null);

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
      if (!chat.threads[id]?.loaded || chat.threads[id].stale) void chat.loadLatest(id);
    });
  });

  // Keep the view pinned to the newest message when it was there already, or when we just sent one.
  $effect.pre(() => {
    const last = thread?.messages.at(-1);
    void thread?.messages.length;
    const follow = untrack(() => atBottom) || (last?.status === "sending" && last.authorId === session.user?.id);
    void tick().then(() => {
      if (follow && scroller) scroller.scrollTop = scroller.scrollHeight;
      void fillViewport();
    });
  });

  // Seen means: the newest message is on screen in the focused window.
  $effect(() => {
    if (windowFocused && atBottom && thread?.loaded && conversation.unreadCount > 0) chat.markRead(conversation.id);
  });

  function onscroll() {
    atBottom = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 32;
    if (scroller.scrollTop < LOAD_OLDER_PX) void loadOlder();
  }

  /** Prepends older messages without moving what's on screen. */
  async function loadOlder() {
    if (!thread?.hasMore || thread.loading) return;
    const before = scroller.scrollHeight;
    await chat.loadOlder(conversation.id);
    await tick();
    scroller.scrollTop += scroller.scrollHeight - before;
  }

  /** If the messages don't fill the view yet, there's nothing to scroll: load more right away. */
  async function fillViewport() {
    if (scroller && thread?.loaded && thread.hasMore && !thread.loading && scroller.scrollHeight <= scroller.clientHeight) {
      await loadOlder();
    }
  }

  function authorName(authorId: string) {
    return chat.users[authorId]?.displayName ?? "Unknown";
  }

  function canChange(message: ChatMessage) {
    return message.authorId === session.user?.id && !message.status && editingId !== message.id;
  }

  function oncontextmenu(e: MouseEvent, message: ChatMessage) {
    // Other messages, selected text and links keep the system menu, e.g. for copying.
    const onLink = e.target instanceof Element && e.target.closest("a");
    if (!canChange(message) || onLink || !getSelection()?.isCollapsed) return;
    e.preventDefault();
    menu = { message, x: e.clientX, y: e.clientY };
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
              title={formatFullTime(message.createdAt)}
              oncontextmenu={(e) => oncontextmenu(e, message)}
            >
              {#if editingId === message.id}
                <MessageEditor {message} onclose={() => (editingId = null)} />
              {:else}
                {#if message.content}
                  <div class="markdown">{@html renderMarkdown(message.content)}</div>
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
              {#if canChange(message)}
                <button
                  class="more"
                  class:open={menu?.message.id === message.id}
                  onclick={(e) => openMenu(e, message)}
                  aria-label="Message options"
                  aria-haspopup="menu"><Icon name="more" size={16} /></button
                >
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
  </div>
</div>

{#if menu}
  {@const { message, x, y } = menu}
  <ContextMenu
    {x}
    {y}
    onclose={() => (menu = null)}
    items={[
      { label: "Edit", icon: "edit", action: () => (editingId = message.id) },
      {
        label: "Delete",
        icon: "trash",
        action: () => {
          deleting = message;
          confirmingDelete = true;
        },
      },
    ]}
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

  .more {
    position: absolute;
    top: 0;
    right: 0;
    display: flex;
    align-items: center;
    justify-content: center;
    width: 24px;
    height: 24px;
    padding: 0;
    background: var(--surface-2);
    color: var(--text-2);
    opacity: 0;
  }

  .message:hover .more,
  .more:focus-visible,
  .more.open {
    opacity: 1;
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
