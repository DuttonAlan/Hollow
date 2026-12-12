<script lang="ts">
  import { page } from "$app/state";
  import CallBanner from "#lib/components/CallBanner.svelte";
  import CallPanel from "#lib/components/CallPanel.svelte";
  import Composer from "#lib/components/Composer.svelte";
  import FindPanel from "#lib/components/FindPanel.svelte";
  import GroupDetails from "#lib/components/GroupDetails.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import MessageList from "#lib/components/MessageList.svelte";
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { find } from "#lib/find.svelte.ts";
  import { pins } from "#lib/pins.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { isSearchShortcut, SEARCH_SHORTCUT } from "#lib/shortcuts.ts";
  import { activeStatus, availabilityLabel, statusText } from "#lib/status.ts";
  import { filesIn, uploads } from "#lib/uploads.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";

  const conversation = $derived(chat.get(page.params.id ?? ""));
  let showDetails = $state(false);
  const partner = $derived(conversation?.kind === "direct" ? chat.partner(conversation) : undefined);
  const partnerStatus = $derived(activeStatus(partner?.customStatus));

  const inCall = $derived(!!conversation && voice.conversationId === conversation.id);
  const callLabel = $derived(
    inCall ? "Open call" : conversation && calls.get(conversation.id) ? "Join call" : "Start call",
  );

  const muteLabel = $derived(conversation?.isMuted ? "Turn on notifications" : "Turn off notifications");

  // Opening a conversation that was removed from the list, e.g. from Home or a notification, puts it back.
  $effect(() => {
    if (conversation?.isHidden) void chat.setHidden(conversation.id, false);
  });

  // Removed from the group while its details were open: don't open them for the next one.
  $effect(() => {
    if (!conversation) showDetails = false;
  });

  function onkeydown(e: KeyboardEvent) {
    if (!conversation || !isSearchShortcut(e)) return;
    e.preventDefault();
    find.open("search");
  }

  let dragging = $state(false);
  let dragEnd: ReturnType<typeof setTimeout> | undefined;

  // `dragover` repeats while files are held over the chat. Webviews don't reliably report where a drag leaves to,
  // so the hint goes away once the event stops coming.
  function ondragover(e: DragEvent) {
    if (!e.dataTransfer?.types.includes("Files")) return;
    e.preventDefault();
    e.dataTransfer.dropEffect = "copy";
    dragging = true;
    clearTimeout(dragEnd);
    dragEnd = setTimeout(() => (dragging = false), 500);
  }

  function ondrop(e: DragEvent) {
    e.preventDefault();
    clearTimeout(dragEnd);
    dragging = false;
    if (conversation) uploads.add(conversation.id, filesIn(e.dataTransfer));
  }
</script>

<svelte:window {onkeydown} />

{#if conversation}
  <!-- The button in the composer does the same for keyboards. -->
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div class="conversation" {ondragover} {ondrop}>
    <header>
      {#if partner}
        {@const id = partner.id}
        <h1><button class="title" onclick={(e) => profileCard.open(id, e)}>{chat.title(conversation)}</button></h1>
        <span>
          @{partner.username}{#if presence.known}{" · "}{availabilityLabel(presence.status(partner.id))}{/if}
        </span>
        {#if partnerStatus}<span class="custom">{statusText(partnerStatus)}</span>{/if}
      {:else}
        <h1>{chat.title(conversation)}</h1>
      {/if}
      {#if conversation.kind === "group"}
        <span>{conversation.members.length} {conversation.members.length === 1 ? "member" : "members"}</span>
      {/if}
      <div class="actions">
        <button class:active={inCall} onclick={() => voice.join(conversation.id)} aria-label={callLabel} title={callLabel}>
          <Icon name="call" />
        </button>
        <button
          class:active={find.panel === "search"}
          onclick={() => find.toggle("search")}
          aria-label="Search"
          aria-pressed={find.panel === "search"}
          title="Search ({SEARCH_SHORTCUT})"
        >
          <Icon name="search" />
        </button>
        <button
          class:active={find.panel === "pins"}
          onclick={() => find.toggle("pins")}
          aria-label="Pinned messages"
          aria-pressed={find.panel === "pins"}
          title="Pinned messages"
        >
          <Icon name="pin" />
        </button>
        <button
          class:active={find.panel === "gallery"}
          onclick={() => find.toggle("gallery")}
          aria-label="Images"
          aria-pressed={find.panel === "gallery"}
          title="Images"
        >
          <Icon name="image" />
        </button>
        <button
          onclick={() => chat.setMuted(conversation.id, !conversation.isMuted)}
          aria-label={muteLabel}
          title={muteLabel}
        >
          <Icon name={conversation.isMuted ? "bellOff" : "bell"} />
        </button>
        {#if conversation.kind === "group"}
          <button onclick={() => (showDetails = true)} aria-label="Members" title="Members"><Icon name="members" /></button>
        {/if}
      </div>
    </header>
    <div class="body">
      <div class="chat">
        {#if voice.failure?.conversationId === conversation.id}
          <div class="failure" role="alert">
            <p>{voice.failure.message}</p>
            <button onclick={() => (voice.failure = null)} aria-label="Dismiss" title="Dismiss"><Icon name="close" /></button>
          </div>
        {/if}
        {#if pins.failure?.conversationId === conversation.id}
          <div class="failure" role="alert">
            <p>{pins.failure.message}</p>
            <button onclick={() => (pins.failure = null)} aria-label="Dismiss" title="Dismiss"><Icon name="close" /></button>
          </div>
        {/if}
        {#if inCall && voice.expanded}<CallPanel />{:else}<CallBanner conversationId={conversation.id} />{/if}
        {#key conversation.id}
          <MessageList {conversation} />
          {#if conversation.kind === "group"}<GroupDetails bind:open={showDetails} {conversation} />{/if}
          <Composer conversationId={conversation.id} placeholder="Message {chat.title(conversation)}" />
        {/key}
      </div>
      {#if find.panel}<FindPanel {conversation} />{/if}
    </div>
    {#if dragging}<div class="drop">Drop files to add them to your message</div>{/if}
  </div>
{:else if chat.loaded}
  <p class="missing">This conversation doesn't exist or you're not a member.</p>
{/if}

<style>
  .conversation {
    position: relative;
    display: flex;
    flex: 1;
    flex-direction: column;
    min-height: 0;
  }

  .body {
    display: flex;
    flex: 1;
    min-height: 0;
  }

  .chat {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
  }

  .drop {
    position: absolute;
    inset: var(--space-8);
    display: flex;
    align-items: center;
    justify-content: center;
    border: 2px dashed var(--accent);
    border-radius: var(--radius);
    background: color-mix(in srgb, var(--surface) 90%, transparent);
    font-weight: 500;
    pointer-events: none;
  }

  header {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    flex-shrink: 0;
    height: 64px;
    padding: 0 var(--space-24);
    border-bottom: 1px solid var(--line);
  }

  h1 {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  h1 .title {
    display: block;
    width: auto;
    max-width: 100%;
    height: auto;
    overflow: hidden;
    color: var(--text);
    font-weight: inherit;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  h1 .title:hover {
    background: none;
    text-decoration: underline;
  }

  span.custom {
    flex-shrink: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .actions {
    display: flex;
    flex-shrink: 0;
    gap: var(--space-8);
    margin-left: auto;
  }

  .failure {
    display: flex;
    align-items: center;
    flex-shrink: 0;
    gap: var(--space-16);
    margin: var(--space-16) var(--space-24) 0;
    padding: var(--space-8) var(--space-8) var(--space-8) var(--space-16);
    border-radius: var(--radius);
    background: var(--bad-soft);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .failure p {
    flex: 1;
  }

  span {
    flex-shrink: 0;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  button:hover {
    background: var(--hover);
    color: var(--text);
  }

  button.active {
    color: var(--accent);
  }

  .missing {
    margin: auto;
    color: var(--text-2);
  }
</style>
