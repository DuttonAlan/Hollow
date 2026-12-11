<script lang="ts" module>
  /** Formats the server can make a picture from. */
  export const PICTURE_TYPES = "image/png,image/jpeg,image/gif,image/webp";
</script>

<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import type { Crop } from "#lib/profile.ts";
  import Dialog from "./Dialog.svelte";

  // Choosing the square of a picture to keep: drag to move it, scroll or use the slider to zoom. The square is
  // in the picture's own pixels, as the webview shows it (turned the way its orientation says).
  interface Props {
    open?: boolean;
    file: File | null;
    /** Groups get rounded squares, people circles. */
    group?: boolean;
    onsave: (crop: Crop) => Promise<void>;
  }

  let { open = $bindable(false), file, group = false, onsave }: Props = $props();

  /** Size of the view in pixels. */
  const VIEW = 288;
  /** Zooming in stops when the square is this many of the picture's pixels wide. */
  const MIN_CROP = 64;
  const STEP = 16;

  let url = $state<string | null>(null);
  let width = $state(0);
  let height = $state(0);
  let zoom = $state(1);
  /** Where the middle of the square was moved to, in the picture's pixels. */
  let cx = $state(0);
  let cy = $state(0);
  let busy = $state(false);
  let error = $state<string | null>(null);
  let drag: { x: number; y: number } | null = null;

  const shortest = $derived(Math.min(width, height));
  const maxZoom = $derived(Math.max(1, shortest / MIN_CROP));
  /** Screen pixels per picture pixel. */
  const scale = $derived(shortest ? (VIEW / shortest) * zoom : 0);
  const size = $derived(shortest / zoom);

  $effect(() => {
    if (!open || !file) return;
    const objectUrl = URL.createObjectURL(file);
    url = objectUrl;
    width = height = 0;
    zoom = 1;
    error = null;
    return () => {
      URL.revokeObjectURL(objectUrl);
      url = null;
    };
  });

  // The middle of the square, moved so the square stays inside the picture.
  const midX = $derived(Math.min(Math.max(cx, size / 2), width - size / 2));
  const midY = $derived(Math.min(Math.max(cy, size / 2), height - size / 2));

  function onload(e: Event) {
    const image = e.currentTarget as HTMLImageElement;
    width = image.naturalWidth;
    height = image.naturalHeight;
    cx = width / 2;
    cy = height / 2;
  }

  function onpointerdown(e: PointerEvent) {
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
    drag = { x: e.clientX, y: e.clientY };
  }

  function onpointermove(e: PointerEvent) {
    if (!drag || !scale) return;
    cx = midX - (e.clientX - drag.x) / scale;
    cy = midY - (e.clientY - drag.y) / scale;
    drag = { x: e.clientX, y: e.clientY };
  }

  function onwheel(e: WheelEvent) {
    e.preventDefault();
    zoom = Math.min(Math.max(zoom * Math.exp(-e.deltaY * 0.002), 1), maxZoom);
  }

  function onkeydown(e: KeyboardEvent) {
    const moves: Record<string, [number, number]> = {
      ArrowLeft: [-STEP, 0],
      ArrowRight: [STEP, 0],
      ArrowUp: [0, -STEP],
      ArrowDown: [0, STEP],
    };
    const move = moves[e.key];
    if (!move || !scale) return;
    e.preventDefault();
    cx = midX + move[0] / scale;
    cy = midY + move[1] / scale;
  }

  async function save() {
    if (!shortest) return;
    busy = true;
    error = null;
    try {
      const side = Math.round(size);
      await onsave({
        x: Math.min(Math.max(Math.round(midX - size / 2), 0), width - side),
        y: Math.min(Math.max(Math.round(midY - size / 2), 0), height - side),
        size: side,
      });
      open = false;
    } catch (e) {
      error = (e instanceof ApiError && (e.field("file") ?? e.field("crop"))) || errorMessage(e);
    } finally {
      busy = false;
    }
  }
</script>

<Dialog bind:open title="Choose the picture">
  <div class="crop">
    <!-- Arrow keys move the picture, the slider zooms. -->
    <!-- svelte-ignore a11y_no_noninteractive_tabindex, a11y_no_noninteractive_element_interactions -->
    <div
      class="view"
      style:width="{VIEW}px"
      style:height="{VIEW}px"
      role="application"
      aria-label="Picture. Drag or use the arrow keys to move it."
      tabindex="0"
      {onpointerdown}
      {onpointermove}
      onpointerup={() => (drag = null)}
      onpointercancel={() => (drag = null)}
      {onwheel}
      {onkeydown}
    >
      {#if url}
        <img
          src={url}
          alt=""
          draggable="false"
          {onload}
          onerror={() => (error = "This file isn't a picture Hollow can show.")}
          style:width="{width * scale}px"
          style:height="{height * scale}px"
          style:transform="translate({VIEW / 2 - midX * scale}px, {VIEW / 2 - midY * scale}px)"
          class:hidden={!shortest}
        />
      {/if}
      <div class="mask" class:group></div>
    </div>

    <label class="zoom">
      <span>Zoom</span>
      <input type="range" min="1" max={maxZoom} step="0.01" bind:value={zoom} disabled={maxZoom === 1} />
    </label>

    {#if error}<p class="error" role="alert">{error}</p>{/if}

    <div class="actions">
      <button onclick={() => (open = false)}>Cancel</button>
      <button class="primary" onclick={save} disabled={busy || !shortest}>{busy ? "Saving…" : "Save"}</button>
    </div>
  </div>
</Dialog>

<style>
  .crop {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: var(--space-16);
  }

  .view {
    position: relative;
    overflow: hidden;
    border-radius: var(--radius-sm);
    background: var(--bg);
    cursor: grab;
    touch-action: none;
  }

  .view:active {
    cursor: grabbing;
  }

  img {
    position: absolute;
    top: 0;
    left: 0;
    max-width: none;
    transform-origin: 0 0;
    user-select: none;
  }

  .hidden {
    visibility: hidden;
  }

  /* Darkens what will be cut off. */
  .mask {
    position: absolute;
    inset: 0;
    border-radius: 50%;
    box-shadow: 0 0 0 var(--space-64) color-mix(in srgb, var(--bg) 70%, transparent);
    pointer-events: none;
  }

  /* As round as a group's avatar: 8px at 40px. */
  .mask.group {
    border-radius: 20%;
  }

  .zoom {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    width: 100%;
  }

  .zoom span {
    font-weight: 500;
  }

  .zoom input {
    flex: 1;
    accent-color: var(--accent);
  }

  .error {
    align-self: stretch;
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    gap: var(--space-8);
    align-self: stretch;
  }
</style>
