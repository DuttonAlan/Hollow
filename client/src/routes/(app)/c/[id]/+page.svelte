<script lang="ts">
  import { page } from "$app/state";
  import Composer from "#lib/components/Composer.svelte";
  import GroupDetails from "#lib/components/GroupDetails.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import MessageList from "#lib/components/MessageList.svelte";
  import { chat } from "#lib/chat.svelte.ts";

  const conversation = $derived(chat.get(page.params.id ?? ""));
  let showDetails = $state(false);
  const partner = $derived(conversation ? chat.partner(conversation) : undefined);

  // Removed from the group while its details were open: don't open them for the next one.
  $effect(() => {
    if (!conversation) showDetails = false;
  });
</script>

{#if conversation}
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
{:else if chat.loaded}
  <p class="missing">This conversation doesn't exist or you're not a member.</p>
{/if}

<style>
  header {
    display: flex;
    align-items: center;
    gap: var(--space-8);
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
