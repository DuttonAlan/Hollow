<script lang="ts">
  import { page } from "$app/state";
  import Composer from "#lib/components/Composer.svelte";
  import MessageList from "#lib/components/MessageList.svelte";
  import { chat } from "#lib/chat.svelte.ts";

  const conversation = $derived(chat.get(page.params.id ?? ""));
  const partner = $derived(conversation ? chat.partner(conversation) : undefined);
</script>

{#if conversation}
  <header>
    <h1>{chat.title(conversation)}</h1>
    {#if conversation.kind === "direct" && partner}<span>@{partner.username}</span>{/if}
  </header>
  {#key conversation.id}
    <MessageList {conversation} />
    <Composer conversationId={conversation.id} placeholder="Message {chat.title(conversation)}" />
  {/key}
{:else if chat.loaded}
  <p class="missing">This conversation doesn't exist or you're not a member.</p>
{/if}

<style>
  header {
    display: flex;
    align-items: baseline;
    gap: var(--space-8);
    flex-shrink: 0;
    height: 64px;
    padding: var(--space-16) var(--space-24);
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
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .missing {
    margin: auto;
    color: var(--text-2);
  }
</style>
