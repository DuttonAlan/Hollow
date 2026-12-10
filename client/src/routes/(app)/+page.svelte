<script lang="ts">
  import Icon from "#lib/components/Icon.svelte";
  import { chat } from "#lib/chat.svelte.ts";
</script>

<div class="empty">
  <span class="icon"><Icon name="chat" size={48} /></span>
  <h1>{chat.conversations.length ? "Pick a conversation" : "No conversations yet"}</h1>
  <p>Start a new one with the + button next to Hollow.</p>
</div>

<style>
  .empty {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: var(--space-8);
    height: 100%;
    padding: var(--space-24);
    text-align: center;
    color: var(--text-2);
  }

  .icon {
    display: flex;
    margin-bottom: var(--space-8);
    color: var(--accent);
  }

  .icon :global(svg) {
    stroke-width: 1.5;
  }

  h1 {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    color: var(--text);
  }
</style>
