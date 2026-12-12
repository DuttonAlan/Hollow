<script lang="ts">
  import { onMount } from "svelte";
  import { soundboard } from "#lib/soundboard.svelte.ts";

  // The soundboard's sounds, above what opened it. Playing one keeps it open, so several can follow each other;
  // Escape or a click outside closes it.
  let { anchor, onclose }: { anchor: DOMRect; onclose: () => void } = $props();

  const WIDTH = 352;
  const MAX_HEIGHT = 320;
  const GAP = 8;

  let dialog: HTMLDialogElement;

  const left = $derived(Math.max(GAP, Math.min(anchor.left, window.innerWidth - WIDTH - GAP)));
  const bottom = $derived(Math.max(GAP, window.innerHeight - anchor.top + GAP));

  onMount(() => dialog.showModal());

  function onclick(e: MouseEvent) {
    // Only the backdrop is the dialog itself: the panel fills all of it.
    if (e.target === dialog) onclose();
  }
</script>

<svelte:window onresize={onclose} />

<!-- Escape closes it like any dialog; the click is only for the backdrop. -->
<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
<dialog
  bind:this={dialog}
  onclose={onclose}
  {onclick}
  aria-label="Soundboard"
  style:left="{left}px"
  style:bottom="{bottom}px"
  style:width="{WIDTH}px"
  style:max-height="{MAX_HEIGHT}px"
>
  <div class="panel">
    {#if soundboard.sounds.length > 0}
      <div class="grid">
        {#each soundboard.sounds as sound (sound.id)}
          <button
            type="button"
            disabled={soundboard.coolingDown}
            onclick={() => soundboard.play(sound)}
            title="Play {sound.name} for everyone in the call"
          >
            {#if sound.emoji}<span class="emoji" aria-hidden="true">{sound.emoji}</span>{/if}
            <span class="name">{sound.name}</span>
          </button>
        {/each}
      </div>
    {:else}
      <p class="note">
        No sounds yet. Add some in <a href="/settings/soundboard" onclick={onclose}>Settings → Soundboard</a>.
      </p>
    {/if}
  </div>
</dialog>

<style>
  dialog {
    position: fixed;
    top: auto;
    margin: 0;
    padding: 0;
    border: 1px solid var(--line-strong);
    border-radius: var(--radius);
    background: var(--surface-2);
    color: var(--text);
  }

  dialog::backdrop {
    background: transparent;
  }

  .panel {
    padding: var(--space-16);
    overflow-y: auto;
  }

  .grid {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: var(--space-8);
  }

  .grid button {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    min-width: 0;
    padding: 0 var(--space-8);
    background: var(--surface);
    text-align: left;
  }

  .grid button:hover:not(:disabled) {
    background: var(--hover);
  }

  .emoji {
    flex-shrink: 0;
    font-size: var(--font-size-lg);
  }

  .name {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .note {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .note a {
    color: var(--accent);
  }
</style>
