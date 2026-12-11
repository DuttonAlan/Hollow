<script lang="ts">
  import { voice } from "#lib/voice.svelte.ts";
  import Icon from "./Icon.svelte";
</script>

<button onclick={() => voice.leave()} aria-label="Leave call" title="Leave call"><Icon name="hangUp" /></button>

<style>
  button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex: 1;
    min-width: var(--space-64);
    padding: 0;
    border-color: transparent;
    background: var(--bad);
    color: var(--on-bad);
  }

  button:hover:not(:disabled) {
    border-color: transparent;
    background: color-mix(in srgb, var(--bad) 88%, var(--text));
  }
</style>
