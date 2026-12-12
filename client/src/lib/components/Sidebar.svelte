<script lang="ts">
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { gateway } from "#lib/gateway.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { setAvailability, setStatus } from "#lib/profile.ts";
  import { session } from "#lib/session.svelte.ts";
  import { settings } from "#lib/settings.svelte.ts";
  import { activeStatus, availabilityLabel, statusText } from "#lib/status.ts";
  import type { Availability, Conversation } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import ContextMenu, { type MenuItem } from "./ContextMenu.svelte";
  import Icon from "./Icon.svelte";
  import NewConversation from "./NewConversation.svelte";
  import StatusDialog from "./StatusDialog.svelte";
  import StatusDot from "./StatusDot.svelte";
  import UpdateReady from "./UpdateReady.svelte";
  import VoiceStatus from "./VoiceStatus.svelte";

  let finding = $state(false);
  let statusMenu = $state<{ x: number; y: number } | null>(null);
  let settingStatus = $state(false);
  const onHome = $derived(page.url.pathname === "/");
  const inSettings = $derived(page.url.pathname.startsWith("/settings"));
  let query = $state("");

  const statusLabel = $derived(
    {
      connected: gateway.latencyMs !== null ? `Connected · ${gateway.latencyMs} ms` : "Connected",
      connecting: "Connecting…",
      disconnected: "Disconnected",
      error: "Can't reach server",
    }[gateway.status],
  );

  /** By name, and for people by username too. Searching also finds conversations removed from the list. */
  const matching = $derived.by(() => {
    const q = query.trim().toLowerCase();
    if (!q) return chat.conversations.filter((c) => !c.isHidden || page.url.pathname === `/c/${c.id}`);
    return chat.conversations.filter((c) => {
      const username = c.kind === "direct" ? chat.partner(c)?.username : undefined;
      return chat.title(c).toLowerCase().includes(q) || username?.toLowerCase().includes(q);
    });
  });

  /** Each category keeps the most recently active conversation first. Empty ones are left out. */
  const categories = $derived(
    (settings.conversationList === "together"
      ? [{ title: undefined, conversations: matching }]
      : [
          { title: "Groups", conversations: matching.filter((c) => c.kind === "group") },
          { title: "Direct", conversations: matching.filter((c) => c.kind === "direct") },
        ]
    ).filter((category) => category.conversations.length > 0),
  );

  const ownStatus = $derived(activeStatus(session.user?.customStatus));

  const statusItems = $derived<MenuItem[]>([
    ...(["online", "away", "doNotDisturb"] as const).map((availability: Availability) => ({
      label: availabilityLabel(availability),
      icon: { status: availability },
      checked: session.user?.availability === availability,
      action: () => run(() => setAvailability(availability)),
    })),
    {
      label: ownStatus ? "Change status" : "Set a status",
      icon: "edit",
      separated: true,
      action: () => (settingStatus = true),
    },
    ...(ownStatus
      ? [
          {
            label: "Clear status",
            icon: "close",
            action: () =>
              run(() =>
                setStatus({ availability: session.user!.availability, emoji: null, text: null, expiresAt: null }),
              ),
          } satisfies MenuItem,
        ]
      : []),
    { label: "Profile", icon: "person", action: () => void goto("/settings/profile") },
  ]);

  function run(change: () => Promise<void>) {
    change().catch((e: unknown) => console.warn("[sidebar] could not change the status", e));
  }

  function openStatusMenu(e: MouseEvent) {
    const { left, top } = (e.currentTarget as HTMLElement).getBoundingClientRect();
    statusMenu = { x: left, y: top };
  }

  /** Leaves it first if it is open, or opening it would put it back right away. */
  async function remove(conversation: Conversation) {
    if (page.url.pathname === `/c/${conversation.id}`) await goto("/");
    void chat.setHidden(conversation.id, true);
  }
</script>

{#snippet item(conversation: Conversation)}
  {@const href = `/c/${conversation.id}`}
  {@const unread = conversation.unreadCount}
  {@const active = page.url.pathname === href}
  {@const partner = conversation.kind === "direct" ? chat.partner(conversation) : undefined}
  <div class="row">
    <a {href} class="conversation" class:active class:unread={unread > 0} aria-current={active ? "page" : undefined}>
      <Avatar
        id={chat.avatarId(conversation)}
        name={chat.title(conversation)}
        size={24}
        group={conversation.kind === "group"}
        status={partner ? presence.status(partner.id) : null}
      />
      <span class="title">{chat.title(conversation)}</span>
      {#if calls.get(conversation.id)}
        <span class="call" role="img" aria-label="Call in progress" title="Call in progress"><Icon name="speaker" size={16} /></span>
      {/if}
      {#if conversation.isMuted}
        <span class="muted" role="img" aria-label="Notifications off" title="Notifications off"><Icon name="bellOff" size={16} /></span>
      {/if}
      {#if unread > 0}
        <span class="badge" role="img" aria-label="{unread} unread">{unread > 99 ? "99+" : unread}</span>
      {/if}
    </a>
    <button
      class="remove"
      onclick={() => remove(conversation)}
      aria-label="Remove {chat.title(conversation)} from the list"
      title="Remove from the list"
    >
      <Icon name="close" size={16} />
    </button>
  </div>
{/snippet}

<aside>
  <header>
    <span>Hollow</span>
    <button class="icon" onclick={() => (finding = true)} aria-label="New message" title="New message">
      <Icon name="plus" />
    </button>
  </header>

  <nav class="home" aria-label="Home">
    <a href="/" class="conversation" class:active={onHome} aria-current={onHome ? "page" : undefined}>
      <Icon name="home" size={24} />
      <span class="title">Home</span>
    </a>
  </nav>

  <label class="search">
    <Icon name="search" size={16} />
    <input
      bind:value={query}
      onkeydown={(e) => {
        if (e.key === "Escape") query = "";
      }}
      placeholder="Search"
      aria-label="Search conversations"
      autocomplete="off"
      spellcheck="false"
    />
  </label>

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
        {#if query.trim()}
          <p>No matches.</p>
        {:else}
          <p>No conversations yet.</p>
          <button onclick={() => (finding = true)}>Find someone</button>
        {/if}
      </div>
    {/each}
  </nav>

  <UpdateReady />
  <VoiceStatus />

  <footer>
    <button
      class="profile"
      onclick={openStatusMenu}
      aria-haspopup="menu"
      aria-expanded={!!statusMenu}
      title="{statusLabel} · {settings.serverUrl}"
    >
      <span class="own">
        <Avatar id={session.user?.id ?? ""} name={session.user?.displayName ?? "?"} size={32} />
        {#if gateway.status === "connected" && session.user}
          <span class="ring"><StatusDot status={session.user.availability} /></span>
        {:else}
          <span class="dot {gateway.status}"></span>
        {/if}
      </span>
      <span class="me">
        <span class="name">{session.user?.displayName}</span>
        <span class="status">
          {#if gateway.status === "connected" && ownStatus}{statusText(ownStatus)}{:else}{statusLabel}{/if}
        </span>
      </span>
    </button>
    <a href="/settings" class="icon" aria-current={inSettings ? "page" : undefined} aria-label="Settings" title="Settings">
      <Icon name="settings" />
    </a>
  </footer>
</aside>

<NewConversation bind:open={finding} />
<StatusDialog bind:open={settingStatus} />
{#if statusMenu}
  <ContextMenu x={statusMenu.x} y={statusMenu.y} items={statusItems} onclose={() => (statusMenu = null)} />
{/if}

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
    padding: var(--space-16) var(--space-16) var(--space-8);
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    font-weight: 600;
    letter-spacing: -0.01em;
  }

  .icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    height: var(--control);
    padding: 0;
    border-color: transparent;
    border-radius: var(--radius-sm);
    background: none;
    color: var(--text-2);
  }

  .icon:hover {
    background: var(--hover);
    color: var(--text);
  }

  .icon[aria-current] {
    color: var(--accent);
  }

  .search {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
    height: var(--control);
    margin: 0 var(--space-16) var(--space-16);
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    color: var(--text-2);
  }

  .search:focus-within {
    box-shadow: 0 0 0 1px var(--accent);
  }

  .search input,
  .search input:focus-visible {
    flex: 1;
    min-width: 0;
    padding: 0;
    border: none;
    background: none;
    box-shadow: none;
    color: var(--text);
  }

  nav {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: 0 var(--space-8);
  }

  /* As wide as the search field below it. */
  .home {
    padding: 0 var(--space-16) var(--space-8);
  }

  .home .active :global(svg) {
    color: var(--accent);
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
    font-weight: 400;
    letter-spacing: normal;
  }

  .conversation {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
    height: var(--control);
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    color: var(--text-2);
    text-decoration: none;
  }

  .conversation:hover,
  .row:hover .conversation {
    background: var(--hover);
  }

  /* The × sits at the end of the row and takes the place of its icons and badge while it shows. */
  .row {
    position: relative;
    display: flex;
    flex-direction: column;
  }

  .remove {
    position: absolute;
    top: var(--space-4);
    right: var(--space-4);
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 32px;
    height: 32px;
    padding: 0;
    border-color: transparent;
    border-radius: var(--radius-sm);
    background: none;
    color: var(--text-2);
    opacity: 0;
  }

  .row:hover .remove,
  .remove:focus-visible {
    opacity: 1;
  }

  .remove:hover:not(:disabled) {
    border-color: transparent;
    color: var(--text);
  }

  .row:hover .conversation,
  .row:has(.remove:focus-visible) .conversation {
    padding-right: var(--control);
  }

  .row:hover :is(.call, .muted, .badge),
  .row:has(.remove:focus-visible) :is(.call, .muted, .badge) {
    visibility: hidden;
  }

  .conversation.active {
    background: var(--surface-2);
  }

  .conversation.active,
  .conversation.unread {
    color: var(--text);
    font-weight: 600;
  }

  .title {
    flex: 1;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .call {
    display: flex;
    flex-shrink: 0;
    color: var(--accent);
  }

  .muted {
    display: flex;
    flex-shrink: 0;
    color: var(--text-2);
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
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: var(--space-8);
    padding: var(--space-8);
    color: var(--text-2);
  }

  footer {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: 64px;
    padding: 0 var(--space-16);
    border-top: 1px solid var(--line);
  }

  .profile {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex: 1;
    min-width: 0;
    height: 48px;
    padding: 0 var(--space-8);
    margin-left: calc(-1 * var(--space-8));
    border: none;
    background: none;
    text-align: left;
  }

  .profile:hover {
    background: var(--hover);
  }

  .own {
    position: relative;
    display: flex;
  }

  /* A ring in the sidebar's color around the dot. */
  .ring {
    position: absolute;
    right: -2px;
    bottom: -2px;
    display: flex;
    padding: 2px;
    border-radius: 50%;
    background: var(--bg);
  }

  .profile:hover .ring {
    background: linear-gradient(var(--hover), var(--hover)) var(--bg);
  }

  .me {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .name,
  .status {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .name {
    font-weight: 600;
  }

  .status {
    color: var(--text-2);
  }

  .dot {
    position: absolute;
    right: -2px;
    bottom: -2px;
    /* 8px and a ring in the sidebar's color. */
    width: 12px;
    height: 12px;
    border: 2px solid var(--bg);
    border-radius: 50%;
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
