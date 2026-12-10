<script lang="ts">
  import { loadThumbnail, showBlob } from "#lib/media.ts";
  import type { ImageAttachment } from "#lib/types.ts";

  // An image in a message. Its space is reserved from the known dimensions, so the log doesn't jump when it loads.
  let { image, onopen }: { image: ImageAttachment; onopen: () => void } = $props();

  const MAX_WIDTH = 400;
  const MAX_HEIGHT = 304;

  let url = $state<string | null>(null);
  let failed = $state(false);
  let attempt = $state(0);

  const scale = $derived(Math.min(1, MAX_WIDTH / image.width, MAX_HEIGHT / image.height));
  // Very small or narrow images still get enough room to click on; the image is centered in it.
  const width = $derived(Math.max(40, Math.round(image.width * scale)));
  const height = $derived(Math.max(40, Math.round(image.height * scale)));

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
  class="image"
  style:width="{width}px"
  style:aspect-ratio="{width} / {height}"
  onclick={() => (failed ? attempt++ : onopen())}
  aria-label={failed ? `Load ${image.fileName} again` : `Open ${image.fileName}`}
  title={image.fileName}
>
  {#if url}
    <img src={url} alt={image.fileName} draggable="false" />
  {:else if failed}
    <span>Couldn't load. Try again</span>
  {/if}
</button>

<style>
  .image {
    display: flex;
    align-items: center;
    justify-content: center;
    max-width: 100%;
    height: auto;
    padding: 0;
    border: none;
    overflow: hidden;
  }

  img {
    max-width: 100%;
    max-height: 100%;
  }

  span {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
