<script lang="ts">
  import { downloads } from "#lib/downloads.svelte.ts";
  import { formatBytes } from "#lib/format.ts";
  import { loadOriginal, loadThumbnail, showBlob } from "#lib/media.ts";
  import type { ImageAttachment } from "#lib/types.ts";
  import Icon from "./Icon.svelte";

  // One image over the whole window. The thumbnail shows until the original has loaded.
  let { image, onclose }: { image: ImageAttachment; onclose: () => void } = $props();

  let dialog: HTMLDialogElement;
  let thumbnailUrl = $state<string | null>(null);
  let originalUrl = $state<string | null>(null);
  let failed = $state(false);

  const url = $derived(originalUrl ?? thumbnailUrl);
  const download = $derived(downloads.states[image.id]);

  $effect(() => dialog.showModal());
  $effect(() =>
    showBlob(
      loadThumbnail(image.id),
      (u) => (thumbnailUrl = u),
      () => {},
    ),
  );
  $effect(() =>
    showBlob(
      loadOriginal(image.id),
      (u) => (originalUrl = u),
      () => (failed = true),
    ),
  );

  /** Anywhere but the image and the buttons. */
  function onclick(e: MouseEvent) {
    if (e.target instanceof Element && !e.target.closest("img, header")) dialog.close();
  }
</script>

<!-- Escape closes the dialog for keyboards. -->
<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
<dialog bind:this={dialog} {onclose} {onclick} aria-label={image.fileName}>
  <header>
    <span class="name">{image.fileName}</span>
    <span class="detail" class:failed={failed || download === "failed"} role="status">
      {#if download === "saving"}Saving…
      {:else if download === "saved"}Saved to Downloads
      {:else if download === "failed"}Couldn't save the image
      {:else if failed}Couldn't load the full image
      {:else}{image.width} × {image.height}, {formatBytes(image.sizeBytes)}{/if}
    </span>
    <button onclick={() => downloads.save(image.id)} disabled={download === "saving"} aria-label="Download" title="Download">
      <Icon name="download" />
    </button>
    <button onclick={() => dialog.close()} aria-label="Close" title="Close (Esc)"><Icon name="close" /></button>
  </header>
  <div class="stage">
    {#if url}
      <!-- The size is set, so the thumbnail takes up the same space as the original. -->
      <img
        src={url}
        alt={image.fileName}
        style:width="{image.width}px"
        style:aspect-ratio="{image.width} / {image.height}"
      />
    {/if}
  </div>
</dialog>

<style>
  dialog {
    width: 100vw;
    max-width: none;
    height: 100vh;
    max-height: none;
    margin: 0;
    padding: 0;
    border: none;
    background: none;
    color: var(--text);
  }

  dialog[open] {
    display: flex;
    flex-direction: column;
  }

  dialog::backdrop {
    background: color-mix(in srgb, var(--bg) 92%, transparent);
  }

  header {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
    padding: var(--space-8) var(--space-16);
    background: var(--bg);
  }

  .name {
    min-width: 0;
    overflow: hidden;
    font-weight: 500;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .detail {
    flex: 1 0 auto;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .failed {
    color: var(--bad);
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
  }

  button:hover:not(:disabled) {
    background: var(--hover);
  }

  .stage {
    display: flex;
    align-items: center;
    justify-content: center;
    flex: 1;
    min-height: 0;
    padding: 0 var(--space-24) var(--space-24);
  }

  img {
    max-width: 100%;
    max-height: 100%;
    object-fit: contain;
  }
</style>
