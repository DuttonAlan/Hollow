<script lang="ts">
  import type { Snippet } from "svelte";
  import Icon from "./Icon.svelte";

  // A modal dialog with a title and a close button. The content only exists while it is open, so it starts fresh.
  let { open = $bindable(false), title, children }: { open?: boolean; title: string; children: Snippet } = $props();

  const titleId = $props.id();
  let dialog: HTMLDialogElement;

  $effect(() => {
    if (open && !dialog.open) dialog.showModal();
    else if (!open && dialog.open) dialog.close();
  });
</script>

<dialog bind:this={dialog} onclose={() => (open = false)} aria-labelledby={titleId}>
  <header>
    <h2 id={titleId}>{title}</h2>
    <button class="icon" onclick={() => (open = false)} aria-label="Close"><Icon name="close" /></button>
  </header>
  {#if open}{@render children()}{/if}
</dialog>

<style>
  dialog {
    width: min(440px, calc(100vw - var(--space-48)));
    max-height: 70vh;
    margin: 15vh auto auto;
    padding: var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface);
    color: var(--text);
  }

  dialog::backdrop {
    background: color-mix(in srgb, var(--bg) 70%, transparent);
  }

  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-8);
    margin-bottom: var(--space-16);
  }

  h2 {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
  }

  button.icon {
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

  button.icon:hover {
    background: var(--hover);
    color: var(--text);
  }
</style>
