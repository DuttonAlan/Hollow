<script lang="ts">
  import { tick, untrack } from "svelte";
  import { chat } from "#lib/chat.svelte.ts";
  import { find } from "#lib/find.svelte.ts";
  import { formatDay, formatTime } from "#lib/format.ts";
  import { gallery } from "#lib/gallery.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import type { GalleryImage } from "#lib/types.ts";
  import GalleryTile from "./GalleryTile.svelte";
  import Lightbox from "./Lightbox.svelte";

  // All images of a conversation, newest first. Older ones load on scrolling down; each opens in the lightbox.
  let { conversationId }: { conversationId: string } = $props();

  /** Start loading older images this close to the bottom. */
  const LOAD_MORE_PX = 400;

  let scroller = $state<HTMLDivElement>();
  /** The image shown in the lightbox, by attachment ID, so it stays the same when newer images arrive. */
  let viewingId = $state<string | null>(null);

  const list = $derived(gallery.get(conversationId));
  const images = $derived(list?.images ?? []);
  const viewingIndex = $derived(viewingId ? images.findIndex((i) => i.image.id === viewingId) : -1);
  const viewing = $derived(viewingIndex >= 0 ? images[viewingIndex] : undefined);

  $effect(() => {
    const id = conversationId;
    untrack(() => {
      const known = gallery.get(id);
      if (!known?.loaded || known.stale || known.error) void gallery.load(id);
    });
  });

  // Keep loading while the grid doesn't fill the panel, as there is nothing to scroll yet.
  $effect(() => {
    void images.length;
    void tick().then(loadMoreIfNear);
  });

  // Stepping past the last loaded image loads the next page, so the lightbox can go on.
  $effect(() => {
    if (viewingIndex >= 0 && viewingIndex >= images.length - 1) untrack(() => void gallery.more(conversationId));
  });

  function loadMoreIfNear() {
    if (!scroller) return;
    if (scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < LOAD_MORE_PX) {
      void gallery.more(conversationId);
    }
  }

  function name(userId: string): string {
    return chat.users[userId]?.displayName ?? people.get(userId)?.displayName ?? "Unknown";
  }

  function caption(item: GalleryImage): string {
    return `${name(item.authorId)}, ${formatDay(item.sentAt)} · ${formatTime(item.sentAt)}`;
  }

  function step(offset: number): (() => void) | undefined {
    const next = images[viewingIndex + offset];
    return next ? () => (viewingId = next.image.id) : undefined;
  }
</script>

<div class="list" bind:this={scroller} onscroll={loadMoreIfNear} aria-busy={list?.loading}>
  {#if images.length}
    <ul>
      {#each images as item (item.image.id)}
        <li>
          <GalleryTile
            image={item.image}
            label="{item.image.fileName}, from {caption(item)}"
            onopen={() => (viewingId = item.image.id)}
          />
        </li>
      {/each}
    </ul>
  {/if}
  {#if list?.error}
    <p class="note error">
      {list.error}
      <button class="link" onclick={() => gallery.retry(conversationId)}>Try again</button>
    </p>
  {:else if list?.loading || !list?.loaded}
    <p class="note">Loading…</p>
  {:else if !images.length}
    <p class="note">No images yet. Every image sent here shows up in this place.</p>
  {/if}
</div>

{#if viewing}
  {@const item = viewing}
  <Lightbox
    image={item.image}
    caption={caption(item)}
    onclose={() => (viewingId = null)}
    onprevious={step(-1)}
    onnext={step(1)}
    onjump={() => void find.jump(conversationId, item.messageId)}
  />
{/if}

<style>
  .list {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: var(--space-16);
  }

  ul {
    display: grid;
    grid-template-columns: repeat(3, 1fr);
    gap: var(--space-8);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .note {
    padding: var(--space-8) 0;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .error {
    color: var(--bad);
  }

  button.link {
    height: auto;
    padding: 0;
    border: none;
    background: none;
    color: var(--accent);
    font-size: inherit;
    line-height: inherit;
  }

  button.link:hover {
    text-decoration: underline;
  }
</style>
