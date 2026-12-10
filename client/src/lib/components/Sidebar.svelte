<script lang="ts">
  import { page } from "$app/state";
  import { chat } from "#lib/chat.svelte.ts";
  import { formatShortTime, summarizeAttachments } from "#lib/format.ts";
  import { gateway } from "#lib/gateway.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { settings } from "#lib/settings.svelte.ts";
  import type { Conversation } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import Icon, { type IconName } from "./Icon.svelte";
  import NewConversation from "./NewConversation.svelte";

  let finding = $state(false);

  const statusLabel = $derived(
    {
      connected: gateway.latencyMs !== null ? `Connected · ${gateway.latencyMs} ms` : "Connected",
      connecting: "Connecting…",
      disconnected: "Disconnected",
      error: "Can't reach server",
    }[gateway.status],
  );

  const links: { href: string; label: string; icon: IconName }[] = [
    { href: "/dev/call", label: "Test call", icon: "call" },
    { href: "/settings", label: "Settings", icon: "settings" },
  ];

  /** Each category keeps the most recently active conversation first. Empty ones are left out. */
  const categories = $derived(
    (settings.conversationList === "together"
      ? [{ title: undefined, conversations: chat.conversations }]
      : [
          { title: "Groups", conversations: chat.conversations.filter((c) => c.kind === "group") },
          { title: "Direct messages", conversations: chat.conversations.filter((c) => c.kind === "direct") },
        ]
    ).filter((category) => category.conversations.length > 0),
  );

  function preview(conversation: Conversation) {
    const last = conversation.lastMessage;
    if (!last) {
      return conversation.kind === "group"
        ? `${conversation.members.length} members`
        : `@${chat.partner(conversation)?.username ?? ""}`;
    }
    const text = last.content.replace(/\s+/g, " ") || summarizeAttachments(last.attachments);
    if (last.authorId === session.user?.id) return `You: ${text}`;
    const author = conversation.kind === "group" && chat.users[last.authorId]?.displayName;
    return author ? `${author}: ${text}` : text;
  }
</script>

{#snippet item(conversation: Conversation)}
  {@const href = `/c/${conversation.id}`}
  {@const unread = conversation.unreadCount}
  <a {href} class="conversation" class:active={page.url.pathname === href} class:unread={unread > 0}>
    <Avatar name={chat.title(conversation)} group={conversation.kind === "group"} />
    <span class="text">
      <span class="top">
        <span class="title">{chat.title(conversation)}</span>
        <time datetime={conversation.lastActivityAt}>{formatShortTime(conversation.lastActivityAt)}</time>
      </span>
      <span class="bottom">
        <span class="preview">{preview(conversation)}</span>
        {#if unread > 0}
          <span class="badge" role="img" aria-label="{unread} unread">{unread > 99 ? "99+" : unread}</span>
        {/if}
      </span>
    </span>
  </a>
{/snippet}

<aside>
  <header>
    <span>Hollow</span>
    <button class="icon" onclick={() => (finding = true)} aria-label="New message" title="New message">
      <Icon name="plus" />
    </button>
  </header>

  <nav class="conversations" aria-label="Conversations">
    {#each categories as { title, conversations } (title)}
      <section aria-label={title}>
        {#if title}<h2>{title}</h2>{/if}
        {#each conversations as conversation (conversation.id)}
          {@render item(conversation)}
        {/each}
      </section>
    {:else}
      <div class="empty">
        <p>No conversations yet.</p>
        <button onclick={() => (finding = true)}>Find someone</button>
      </div>
    {/each}
  </nav>

  <nav class="links">
    {#each links as link (link.href)}
      <a href={link.href} class:active={page.url.pathname === link.href}>
        <Icon name={link.icon} />
        {link.label}
      </a>
    {/each}
  </nav>

  <footer title={settings.serverUrl}>
    <Avatar name={session.user?.displayName ?? "?"} size={32} />
    <span class="me">
      <span class="name">{session.user?.displayName}</span>
      <span class="status"><span class="dot {gateway.status}"></span>{statusLabel}</span>
    </span>
  </footer>
</aside>

<NewConversation bind:open={finding} />

<style>
  aside {
    display: flex;
    flex-direction: column;
    width: var(--sidebar-width);
    flex-shrink: 0;
    background: var(--bg);
    border-right: 1px solid var(--line);
  }

  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    height: 64px;
    padding: 0 var(--space-8) 0 var(--space-16);
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    font-weight: 600;
    letter-spacing: -0.01em;
  }

  button.icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: var(--control);
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--accent);
  }

  button.icon:hover {
    background: var(--hover);
  }

  nav {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: 0 var(--space-8);
  }

  .conversations {
    flex: 1;
    overflow-y: auto;
    padding-bottom: var(--space-8);
  }

  section {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  section + section {
    margin-top: var(--space-8);
  }

  h2 {
    padding: var(--space-8) var(--space-8) var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 500;
  }

  .conversation {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: 56px;
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    color: var(--text);
    text-decoration: none;
  }

  .conversation:hover {
    background: var(--hover);
  }

  .conversation.active {
    background: var(--surface-2);
  }

  .text {
    display: flex;
    flex-direction: column;
    flex: 1;
    min-width: 0;
  }

  .top {
    display: flex;
    align-items: baseline;
    gap: var(--space-8);
  }

  .title {
    flex: 1;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-weight: 500;
  }

  .conversation.unread .title,
  .conversation.active .title {
    font-weight: 600;
  }

  time,
  .preview {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }

  .bottom {
    display: flex;
    align-items: center;
    gap: var(--space-8);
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

  .preview {
    flex: 1;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .empty {
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: var(--space-8);
    padding: var(--space-8);
    color: var(--text-2);
  }

  .links {
    padding-top: var(--space-8);
    padding-bottom: var(--space-8);
    border-top: 1px solid var(--line);
  }

  .links a {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: var(--control);
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    color: var(--text-2);
    text-decoration: none;
  }

  .links a:hover {
    background: var(--hover);
    color: var(--text);
  }

  .links a.active {
    background: var(--surface-2);
    color: var(--text);
    font-weight: 600;
  }

  .links a.active :global(svg) {
    stroke: var(--accent);
  }

  footer {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: 64px;
    padding: 0 var(--space-16);
    border-top: 1px solid var(--line);
  }

  .me {
    display: flex;
    flex-direction: column;
    min-width: 0;
  }

  .name {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-weight: 500;
  }

  .status {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .dot {
    width: 8px;
    height: 8px;
    border-radius: 50%;
    flex-shrink: 0;
    background: var(--text-2);
  }
  .dot.connected {
    background: var(--ok);
  }
  .dot.connecting {
    background: var(--warn);
  }
  .dot.error {
    background: var(--bad);
  }
</style>
