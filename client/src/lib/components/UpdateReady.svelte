<script lang="ts">
  import { updates } from "#lib/updates.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";

  const inCall = $derived(voice.conversationId !== null);
</script>

{#if updates.status === "ready" || updates.status === "installing"}
  <section aria-label="Update">
    <p>
      <span class="title">Hollow {updates.version} is ready</span>
      {inCall ? "Restart once you've left the call." : "Restart Hollow to use it."}
    </p>
    <button class="primary" onclick={() => updates.restart()} disabled={inCall || updates.status === "installing"}>
      {updates.status === "installing" ? "Restarting…" : "Restart"}
    </button>
  </section>
{/if}

<style>
  section {
    display: flex;
    flex-direction: column;
    flex-shrink: 0;
    gap: var(--space-8);
    margin: var(--space-16) var(--space-8) var(--space-8);
    padding: var(--space-16);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  p {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .title {
    color: var(--text);
    font-weight: 500;
  }
</style>
