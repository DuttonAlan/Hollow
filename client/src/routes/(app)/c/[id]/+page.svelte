<script lang="ts">
  import { page } from "$app/state";
  import Composer from "#lib/components/Composer.svelte";
  import GroupDetails from "#lib/components/GroupDetails.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import MessageList from "#lib/components/MessageList.svelte";
  import { chat } from "#lib/chat.svelte.ts";
  import { filesIn, uploads } from "#lib/uploads.svelte.ts";

  const conversation = $derived(chat.get(page.params.id ?? ""));
  let showDetails = $state(false);
  const partner = $derived(conversation ? chat.partner(conversation) : undefined);

  // Removed from the group while its details were open: don't open them for the next one.
  $effect(() => {
    if (!conversation) showDetails = false;
  });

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

{#if conversation}
  <!-- The button in the composer does the same for keyboards. -->
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div class="conversation" {ondragover} {ondrop}>
    <header>
      <h1>{chat.title(conversation)}</h1>
      {#if conversation.kind === "direct" && partner}<span>@{partner.username}</span>{/if}
      {#if conversation.kind === "group"}
        <span>{conversation.members.length} {conversation.members.length === 1 ? "member" : "members"}</span>
        <button onclick={() => (showDetails = true)} aria-label="Members" title="Members"><Icon name="members" /></button>
      {/if}
    </header>
    {#key conversation.id}
      <MessageList {conversation} />
      {#if conversation.kind === "group"}<GroupDetails bind:open={showDetails} {conversation} />{/if}
      <Composer conversationId={conversation.id} placeholder="Message {chat.title(conversation)}" />
    {/key}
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
    margin-left: auto;
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  button:hover {
    background: var(--hover);
    color: var(--text);
  }

  .missing {
    margin: auto;
    color: var(--text-2);
  }
</style>
