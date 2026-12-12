<script lang="ts">
  import { loadThumbnail, showBlob } from "#lib/media.ts";
  import type { ImageAttachment } from "#lib/types.ts";

  // A square of the gallery, filled by the image's thumbnail.
  let { image, label, onopen }: { image: ImageAttachment; label: string; onopen: () => void } = $props();

  let url = $state<string | null>(null);
  let failed = $state(false);
  let attempt = $state(0);

  $effect(() => {
    void attempt;
    failed = false;
    return showBlob(
      loadThumbnail(image.id),
      (u) => (url = u),
      () => (failed = true),
    );
  });
</script>

<button
  onclick={() => (failed ? attempt++ : onopen())}
  aria-label={failed ? `Load ${image.fileName} again` : label}
  title={failed ? "Couldn't load. Try again" : label}
>
  {#if url}
    <img src={url} alt="" draggable="false" />
  {:else if failed}
    <span>Try again</span>
  {/if}
</button>

<style>
  button {
    display: flex;
    align-items: center;
    justify-content: center;
    width: 100%;
    height: auto;
    aspect-ratio: 1;
    padding: 0;
    border: none;
    border-radius: var(--radius-sm);
    overflow: hidden;
    background: var(--surface-2);
  }

  button:hover img {
    opacity: 0.85;
  }

  img {
    width: 100%;
    height: 100%;
    object-fit: cover;
  }

  span {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
