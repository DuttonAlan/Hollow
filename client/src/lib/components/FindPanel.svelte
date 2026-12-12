<script lang="ts">
  import { tick, untrack } from "svelte";
  import { chat } from "#lib/chat.svelte.ts";
  import { find, MAX_QUERY_LENGTH } from "#lib/find.svelte.ts";
  import { formatDay, formatTime } from "#lib/format.ts";
  import { highlight } from "#lib/highlight.ts";
  import { people } from "#lib/people.svelte.ts";
  import { pins } from "#lib/pins.svelte.ts";
  import { plainText } from "#lib/preview.ts";
  import { SEARCH_SHORTCUT } from "#lib/shortcuts.ts";
  import type { Conversation, Message } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import GalleryGrid from "./GalleryGrid.svelte";
  import Icon from "./Icon.svelte";

  // Beside a conversation: searching it or all conversations, its pinned messages and its images. A result opens the
  // message.
  let { conversation }: { conversation: Conversation } = $props();

  let field = $state<HTMLInputElement>();

  const pinList = $derived(pins.list(conversation.id));
  const everywhere = $derived(find.scope === "all");

  // A new conversation or scope searches again. Typing searches after a pause.
  $effect(() => {
    const id = conversation.id;
    void find.scope;
    if (find.panel === "search") untrack(() => find.schedule(id, true));
  });

  $effect(() => {
    void find.focusRequests;
    if (find.panel === "search") void tick().then(() => field?.select());
  });

  $effect(() => {
    const id = conversation.id;
    if (find.panel !== "pins") return;
    untrack(() => {
      const list = pins.list(id);
      if (!list?.loaded || list.stale || list.error) void pins.load(id);
    });
  });

  function name(userId: string): string {
    return chat.users[userId]?.displayName ?? people.get(userId)?.displayName ?? "Unknown";
  }

  function when(iso: string): string {
    return `${formatDay(iso)} · ${formatTime(iso)}`;
  }

  function onkeydown(e: KeyboardEvent) {
    if (e.key !== "Escape") return;
    e.preventDefault();
    if (find.query) {
      find.query = "";
      find.schedule(conversation.id, true);
    } else {
      find.close();
    }
  }

  function setScope(scope: "conversation" | "all") {
    find.scope = scope;
    field?.focus();
  }
</script>

{#snippet found(message: Message, words: string[], showConversation: boolean)}
  {@const text = plainText(message.content)}
  {@const where = chat.get(message.conversationId)}
  <button class="hit" onclick={() => find.jump(message.conversationId, message.id)}>
    {#if showConversation && where}
      <span class="where">
        <Avatar id={chat.avatarId(where)} name={chat.title(where)} group={where.kind === "group"} size={24} />
        <span class="ellipsis">{chat.title(where)}</span>
      </span>
    {/if}
    <span class="head">
      <span class="author ellipsis">{name(message.authorId)}</span>
      <time datetime={message.createdAt}>{when(message.createdAt)}</time>
    </span>
    {#if text}
      <span class="text">
        {#each highlight(text, words) as part, i (i)}{#if part.match}<mark>{part.text}</mark>{:else}{part.text}{/if}{/each}
      </span>
    {/if}
    {#each message.attachments as file (file.id)}
      <span class="file">
        <Icon name="file" size={16} />
        <span class="ellipsis">
          {#each highlight(file.fileName, words) as part, i (i)}{#if part.match}<mark>{part.text}</mark>{:else}{part.text}{/if}{/each}
        </span>
      </span>
    {/each}
  </button>
{/snippet}

<aside aria-label={find.panel === "pins" ? "Pinned messages" : find.panel === "gallery" ? "Images" : "Search"}>
  <div class="tabs" role="tablist">
    <button
      role="tab"
      aria-selected={find.panel === "search"}
      class:selected={find.panel === "search"}
      onclick={() => find.open("search")}
    >
      <Icon name="search" size={16} /> Search
    </button>
    <button
      role="tab"
      aria-selected={find.panel === "pins"}
      class:selected={find.panel === "pins"}
      onclick={() => find.open("pins")}
    >
      <Icon name="pin" size={16} /> Pinned
    </button>
    <button
      role="tab"
      aria-selected={find.panel === "gallery"}
      class:selected={find.panel === "gallery"}
      onclick={() => find.open("gallery")}
    >
      <Icon name="image" size={16} /> Images
    </button>
    <button class="close" onclick={() => find.close()} aria-label="Close" title="Close"><Icon name="close" /></button>
  </div>

  {#if find.panel === "search"}
    <div class="controls">
      <input
        bind:this={field}
        bind:value={find.query}
        oninput={() => find.schedule(conversation.id)}
        {onkeydown}
        type="search"
        maxlength={MAX_QUERY_LENGTH}
        placeholder={everywhere ? "Search all conversations" : `Search ${chat.title(conversation)}`}
        aria-label="Search messages"
        spellcheck="false"
      />
      <div class="scope" role="radiogroup" aria-label="Where to search">
        <button role="radio" aria-checked={!everywhere} class:selected={!everywhere} onclick={() => setScope("conversation")}>
          This conversation
        </button>
        <button role="radio" aria-checked={everywhere} class:selected={everywhere} onclick={() => setScope("all")}>
          All conversations
        </button>
      </div>
    </div>

    <div class="list" aria-live="polite" aria-busy={find.loading}>
      {#if !find.searched && !find.loading}
        <p class="note">Find messages by their words or the names of their files. {SEARCH_SHORTCUT} opens this.</p>
      {:else if find.searched && find.results.length === 0 && !find.loading && !find.error}
        <p class="note">Nothing found.</p>
      {/if}
      {#if find.results.length}
        <ul>
          {#each find.results as message (message.id)}
            <li>{@render found(message, find.words, find.searched?.conversationId === null)}</li>
          {/each}
        </ul>
      {/if}
      {#if find.error}
        <p class="note error">
          {find.error}
          <button class="link" onclick={() => (find.results.length ? find.more() : find.schedule(conversation.id, true))}>
            Try again
          </button>
        </p>
      {:else if find.loading}
        <p class="note">Searching…</p>
      {:else if find.hasMore}
        <button class="more" onclick={() => find.more()}>Show older results</button>
      {/if}
    </div>
  {:else if find.panel === "pins"}
    <div class="list">
      {#if pinList?.messages.length}
        <ul>
          {#each pinList.messages as message (message.id)}
            <li class="pinned">
              {@render found(message, [], false)}
              <span class="pinned-by">
                <Icon name="pin" size={16} />
                <span class="ellipsis">Pinned by {name(message.pin?.userId ?? "")}</span>
              </span>
              <button
                class="unpin"
                onclick={() => pins.set(message, false)}
                aria-label="Unpin message from {name(message.authorId)}"
                title="Unpin"><Icon name="close" size={16} /></button
              >
            </li>
          {/each}
        </ul>
      {:else if pinList?.error}
        <p class="note error">
          {pinList.error}
          <button class="link" onclick={() => pins.load(conversation.id)}>Try again</button>
        </p>
      {:else if pinList?.loaded}
        <p class="note">No pinned messages yet. Pin one from its menu, and everyone here can find it again.</p>
      {:else}
        <p class="note">Loading…</p>
      {/if}
    </div>
  {:else}
    {#key conversation.id}<GalleryGrid conversationId={conversation.id} />{/key}
  {/if}
</aside>

<style>
  aside {
    display: flex;
    flex-direction: column;
    flex-shrink: 0;
    width: 360px;
    min-height: 0;
    border-left: 1px solid var(--line);
  }

  .tabs {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    padding: var(--space-16) var(--space-16) 0;
  }

  .tabs button {
    display: inline-flex;
    align-items: center;
    gap: var(--space-4);
    padding: 0 var(--space-8);
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  .tabs button:hover {
    background: var(--hover);
    color: var(--text);
  }

  .tabs button.selected {
    color: var(--accent);
    font-weight: 500;
  }

  .tabs .close {
    justify-content: center;
    width: var(--control);
    margin-left: auto;
    padding: 0;
  }

  .controls {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    padding: var(--space-16);
    border-bottom: 1px solid var(--line);
  }

  .scope {
    display: flex;
    gap: var(--space-8);
  }

  .scope button {
    flex: 1;
    height: var(--space-32);
    padding: 0 var(--space-8);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }

  .scope button.selected {
    border-color: var(--accent);
    color: var(--accent);
  }

  .list {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: var(--space-8);
  }

  ul {
    margin: 0;
    padding: 0;
    list-style: none;
  }

  li {
    position: relative;
  }

  .hit {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    width: 100%;
    height: auto;
    padding: var(--space-8);
    border: none;
    background: none;
    text-align: left;
  }

  .hit:hover {
    background: var(--hover);
  }

  .where,
  .head,
  .file,
  .pinned-by {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    min-width: 0;
  }

  .where {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .head {
    align-items: baseline;
  }

  .author {
    font-weight: 600;
  }

  time {
    flex-shrink: 0;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .text {
    display: -webkit-box;
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 3;
    line-clamp: 3;
    overflow: hidden;
    overflow-wrap: anywhere;
  }

  .file {
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  mark {
    border-radius: 4px;
    background: var(--accent-soft);
    color: var(--accent);
  }

  .ellipsis {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .pinned .hit {
    padding-bottom: var(--space-32);
  }

  .pinned-by {
    position: absolute;
    right: var(--space-8);
    bottom: var(--space-8);
    left: var(--space-8);
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    pointer-events: none;
  }

  .unpin {
    position: absolute;
    top: var(--space-4);
    right: var(--space-4);
    display: flex;
    align-items: center;
    justify-content: center;
    width: var(--space-32);
    height: var(--space-32);
    padding: 0;
    border-color: var(--line-strong);
    color: var(--text-2);
    opacity: 0;
  }

  .unpin:hover {
    color: var(--text);
  }

  li:hover .unpin,
  .unpin:focus-visible {
    opacity: 1;
  }

  .note {
    padding: var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .error {
    color: var(--bad);
  }

  .more {
    width: 100%;
    margin-top: var(--space-8);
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
</style>
