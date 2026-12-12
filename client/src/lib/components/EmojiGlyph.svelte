<script lang="ts">
  import { customEmoji } from "#lib/customEmoji.svelte.ts";

  // One emoji at the size of the text around it: a Unicode one as text, or the picture of a custom one. A custom
  // one that no longer exists shows as its `:name:`.
  let { emoji }: { emoji: string } = $props();

  const custom = $derived(customEmoji.parse(emoji));
  const url = $derived(custom ? customEmoji.url(custom) : undefined);
</script>

{#if custom}
  {#if url}
    <img class="custom-emoji" src={url} alt={emoji} title={emoji} draggable="false" />
  {:else}
    <span class="custom-emoji" role="img" aria-label={emoji}></span>
  {/if}
{:else}
  {emoji}
{/if}

<style>
  .custom-emoji {
    display: inline-block;
    width: 1.25em;
    height: 1.25em;
    object-fit: contain;
    vertical-align: -0.25em;
  }
</style>
