<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { formatDay, formatTime, sameDay } from "#lib/format.ts";
  import { messagePreview } from "#lib/preview.ts";
  import type { Conversation } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";

  // Conversations with unread messages, the most recently active first.
  const unread = $derived(chat.conversations.filter((c) => c.unreadCount > 0));

  function when(iso: string): string {
    return sameDay(new Date(iso), new Date()) ? formatTime(iso) : formatDay(iso);
  }

  function preview(conversation: Conversation): string {
    const message = conversation.lastMessage;
    if (!message) return "";
    const text = messagePreview(message);
    if (conversation.kind !== "group") return text;
    return `${chat.users[message.authorId]?.displayName ?? "Someone"}: ${text}`;
  }
</script>

<section class="unread" aria-labelledby="unread-title">
  <div class="head">
    <h2 id="unread-title">Unread</h2>
    {#if unread.length}
      <button class="link" onclick={() => chat.markAllRead()}>Mark all as read</button>
    {/if}
  </div>

  {#if unread.length}
    <h3>{unread.length === 1 ? "1 conversation" : `${unread.length} conversations`}</h3>
    <ul>
      {#each unread as conversation (conversation.id)}
        {@const count = conversation.unreadCount}
        <li>
          <a href="/c/{conversation.id}">
            <Avatar
              id={chat.avatarId(conversation)}
              name={chat.title(conversation)}
              group={conversation.kind === "group"}
            />
            <span class="text">
              <span class="top">
                <span class="title">{chat.title(conversation)}</span>
                <span class="time">{when(conversation.lastActivityAt)}</span>
              </span>
              <span class="bottom">
                <span class="preview">{preview(conversation)}</span>
                <span class="badge" role="img" aria-label="{count} unread">{count > 99 ? "99+" : count}</span>
              </span>
            </span>
          </a>
        </li>
      {/each}
    </ul>
  {:else}
    <p class="empty">You're all caught up.</p>
  {/if}
</section>

<style>
  .unread {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    min-width: 0;
  }

  .head {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    height: var(--control);
  }

  h2 {
    flex: 1;
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  .link {
    padding: 0 var(--space-8);
    border-color: transparent;
    background: none;
    color: var(--accent);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 500;
  }

  .link:hover:not(:disabled) {
    border-color: transparent;
    background: var(--hover);
  }

  h3 {
    padding-top: var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 400;
    letter-spacing: normal;
  }

  ul {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    list-style: none;
    border: 1px solid var(--line);
    border-radius: var(--radius);
    overflow: hidden;
  }

  li + li {
    border-top: 1px solid var(--line);
  }

  a {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-16);
    color: var(--text);
    text-decoration: none;
  }

  a:hover {
    background: var(--hover);
  }

  .text {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
  }

  .top,
  .bottom {
    display: flex;
    align-items: baseline;
    gap: var(--space-8);
  }

  .bottom {
    align-items: center;
  }

  .title,
  .preview {
    flex: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .title {
    font-weight: 600;
  }

  .time,
  .preview {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .badge {
    flex-shrink: 0;
    min-width: 24px;
    padding: 0 var(--space-4);
    border-radius: var(--radius-sm);
    background: var(--accent);
    color: var(--on-accent);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 600;
    text-align: center;
  }

  .empty {
    padding: var(--space-8) 0;
    color: var(--text-2);
  }
</style>
