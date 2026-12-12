<script lang="ts">
  import { onMount } from "svelte";
  import { customEmoji } from "#lib/customEmoji.svelte.ts";
  import { loadEmoji, recentEmoji, searchEmoji, type Emoji, type EmojiGroup } from "#lib/emoji.svelte.ts";
  import EmojiGlyph from "./EmojiGlyph.svelte";

  // Emoji to pick from, above or below what opened it. A modal dialog: picking, Escape or a click outside closes it.
  // The server's own emoji come first, as `:name:`, unless `custom` is false.
  let {
    anchor,
    label = "Emoji",
    custom = true,
    onpick,
    onclose,
  }: { anchor: DOMRect; label?: string; custom?: boolean; onpick: (emoji: string) => void; onclose: () => void } =
    $props();

  const WIDTH = 352;
  const HEIGHT = 400;
  const GAP = 8;

  let dialog: HTMLDialogElement;
  let groups = $state<EmojiGroup[]>([]);
  let query = $state("");
  let hovered = $state<Emoji | null>(null);
  let failed = $state(false);

  const serverEmoji = $derived<Emoji[]>(
    custom ? customEmoji.all.map((e) => ({ emoji: `:${e.name}:`, label: `:${e.name}:`, tags: e.name.split("_") })) : [],
  );
  const results = $derived(
    query.trim() ? searchEmoji([{ label: "This server", emoji: serverEmoji }, ...groups], query) : null,
  );
  /** Names for the recently used ones, which are only stored as characters. */
  const byEmoji = $derived(
    new Map([...serverEmoji, ...groups.flatMap((g) => g.emoji)].map((e) => [e.emoji, e] as const)),
  );
  /** Custom ones only while they exist, and only where they can be used. */
  const recent = $derived(
    recentEmoji.shown
      .filter((e) => !customEmoji.isWritten(e) || (custom && customEmoji.parse(e)))
      .map((e) => byEmoji.get(e) ?? { emoji: e, label: e, tags: [] }),
  );

  // Above the anchor if it fits (the composer is at the bottom), otherwise below; right-aligned with it.
  const left = $derived(Math.max(GAP, Math.min(anchor.right - WIDTH, window.innerWidth - WIDTH - GAP)));
  const top = $derived(
    anchor.top - GAP - HEIGHT >= GAP
      ? anchor.top - GAP - HEIGHT
      : Math.max(GAP, Math.min(anchor.bottom + GAP, window.innerHeight - HEIGHT - GAP)),
  );

  onMount(() => {
    dialog.showModal();
    loadEmoji()
      .then((loaded) => (groups = loaded))
      .catch((e: unknown) => {
        console.warn("[emoji] could not load", e);
        failed = true;
      });
  });

  function pick(emoji: string) {
    recentEmoji.use(emoji);
    onpick(emoji);
    onclose();
  }

  function onkeydown(e: KeyboardEvent) {
    // The best match, without leaving the search field.
    if (e.key === "Enter" && results?.length) {
      e.preventDefault();
      pick(results[0].emoji);
    }
  }

  function onclick(e: MouseEvent) {
    // Only the backdrop is the dialog itself: the panel fills all of it.
    if (e.target === dialog) onclose();
  }
</script>

<svelte:window onresize={onclose} />

{#snippet grid(list: Emoji[])}
  <div class="grid">
    {#each list as item (item.emoji)}
      <button
        type="button"
        onclick={() => pick(item.emoji)}
        onmouseenter={() => (hovered = item)}
        onfocus={() => (hovered = item)}
        aria-label={item.label}><EmojiGlyph emoji={item.emoji} /></button
      >
    {/each}
  </div>
{/snippet}

<!-- Escape closes it like any dialog; the click is only for the backdrop. -->
<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
<dialog
  bind:this={dialog}
  onclose={onclose}
  {onclick}
  aria-label={label}
  style:left="{left}px"
  style:top="{top}px"
  style:width="{WIDTH}px"
  style:height="{HEIGHT}px"
>
  <div class="panel">
    <!-- svelte-ignore a11y_autofocus -->
    <input bind:value={query} {onkeydown} type="search" placeholder="Search emoji" aria-label="Search emoji" autofocus />
    <div class="list">
      {#if failed}
        <p class="note">Emoji couldn't be loaded.</p>
      {:else if results}
        {#if results.length > 0}
          {@render grid(results)}
        {:else}
          <p class="note">No emoji found.</p>
        {/if}
      {:else}
        <section>
          <h3>Recently used</h3>
          {@render grid(recent)}
        </section>
        {#if serverEmoji.length > 0}
          <section>
            <h3>This server</h3>
            {@render grid(serverEmoji)}
          </section>
        {/if}
        {#each groups as group (group.label)}
          <section>
            <h3>{group.label}</h3>
            {@render grid(group.emoji)}
          </section>
        {/each}
      {/if}
    </div>
    <p class="footer" aria-hidden="true">
      {#if hovered}<span class="preview"><EmojiGlyph emoji={hovered.emoji} /></span>{hovered.label}{/if}
    </p>
  </div>
</dialog>

<style>
  dialog {
    position: fixed;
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
    display: flex;
    flex-direction: column;
    height: 100%;
  }

  input {
    margin: var(--space-16) var(--space-16) var(--space-8);
    background: var(--surface);
  }

  .list {
    flex: 1;
    min-height: 0;
    overflow-y: auto;
    padding: 0 var(--space-16);
  }

  h3 {
    position: sticky;
    top: 0;
    padding: var(--space-8) 0 var(--space-4);
    background: var(--surface-2);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    font-weight: 500;
    line-height: var(--line-height-sm);
  }

  .grid {
    display: grid;
    grid-template-columns: repeat(8, var(--control));
  }

  .grid button {
    width: var(--control);
    padding: 0;
    border: none;
    background: none;
    font-size: var(--font-size-xl);
    line-height: 1;
  }

  .grid button:hover,
  .grid button:focus-visible {
    background: var(--hover);
  }

  .note {
    padding: var(--space-8) 0;
    color: var(--text-2);
  }

  .footer {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: var(--control);
    padding: 0 var(--space-16);
    border-top: 1px solid var(--line);
    overflow: hidden;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    white-space: nowrap;
  }

  .preview {
    font-size: var(--font-size-lg);
  }
</style>
