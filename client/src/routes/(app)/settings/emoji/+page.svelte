<script lang="ts">
  import { errorMessage } from "#lib/api.ts";
  import ConfirmDialog from "#lib/components/ConfirmDialog.svelte";
  import { PICTURE_TYPES } from "#lib/components/CropDialog.svelte";
  import EmojiGlyph from "#lib/components/EmojiGlyph.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { customEmoji, MAX_NAME_LENGTH, NAME_PATTERN, nameFromFile } from "#lib/customEmoji.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import type { CustomEmoji } from "#lib/types.ts";

  let picking = $state<HTMLInputElement>();
  let file = $state<File | null>(null);
  let preview = $state<string | null>(null);
  let name = $state("");
  let busy = $state(false);
  let error = $state<string | null>(null);

  let deleting = $state<CustomEmoji | null>(null);
  let confirmingDelete = $state(false);

  const cleanName = $derived(name.trim().replace(/^:+|:+$/g, "").toLowerCase());
  const nameValid = $derived(new RegExp(`^${NAME_PATTERN}$`).test(cleanName));
  const nameTaken = $derived(nameValid && !!customEmoji.byName(cleanName));

  $effect(() => {
    if (!file) return;
    const url = URL.createObjectURL(file);
    preview = url;
    return () => URL.revokeObjectURL(url);
  });

  function choose(e: Event & { currentTarget: HTMLInputElement }) {
    const chosen = e.currentTarget.files?.[0];
    e.currentTarget.value = "";
    if (!chosen) return;
    file = chosen;
    error = null;
    if (!name.trim()) name = nameFromFile(chosen.name);
  }

  async function add(e: SubmitEvent) {
    e.preventDefault();
    if (!file || !nameValid || nameTaken) return;
    busy = true;
    error = null;
    try {
      await customEmoji.create(file, cleanName);
      file = null;
      preview = null;
      name = "";
    } catch (e) {
      error = errorMessage(e);
    } finally {
      busy = false;
    }
  }

  function addedBy(emoji: CustomEmoji): string {
    return emoji.createdById ? `Added by ${people.name(emoji.createdById)}` : "";
  }
</script>

<SettingsHeader
  title="Emoji"
  description="The server's own emoji, for messages and reactions. Write one as :name: or pick it from the emoji list. Anyone can add or delete them."
/>

<section>
  <h2 class="label">Add an emoji</h2>
  <form class="add" onsubmit={add}>
    <button type="button" class="picture" onclick={() => picking?.click()} aria-label="Choose a picture" title="Choose a picture">
      {#if preview}<img src={preview} alt="" />{:else}<Icon name="image" />{/if}
    </button>
    <input
      bind:value={name}
      placeholder="name"
      aria-label="Name"
      maxlength={MAX_NAME_LENGTH + 2}
      autocomplete="off"
      spellcheck="false"
    />
    <button class="primary" disabled={!file || !nameValid || nameTaken || busy}>Add</button>
  </form>
  <input bind:this={picking} type="file" accept={PICTURE_TYPES} onchange={choose} hidden />
  {#if error}
    <p class="hint error" role="alert">{error}</p>
  {:else if nameTaken}
    <p class="hint error">There is already an emoji called :{cleanName}:.</p>
  {:else if name.trim() && !nameValid}
    <p class="hint error">Use 2 to {MAX_NAME_LENGTH} lower-case letters, digits or underscores.</p>
  {:else}
    <p class="hint">
      A JPEG, PNG, GIF or WebP image, made at most 128 pixels in size. Animated GIFs can be up to 256 KB and 256 pixels.
    </p>
  {/if}
</section>

{#if customEmoji.all.length > 0}
  <section>
    <h2 class="label">On this server</h2>
    <ul class="list">
      {#each customEmoji.all as emoji (emoji.id)}
        <li>
          <span class="glyph"><EmojiGlyph emoji=":{emoji.name}:" /></span>
          <span class="name">:{emoji.name}:</span>
          <span class="hint">{addedBy(emoji)}</span>
          <button
            class="icon"
            onclick={() => {
              deleting = emoji;
              confirmingDelete = true;
            }}
            aria-label="Delete :{emoji.name}:"
            title="Delete"
          >
            <Icon name="trash" />
          </button>
        </li>
      {/each}
    </ul>
  </section>
{/if}

<ConfirmDialog
  bind:open={confirmingDelete}
  title="Delete :{deleting?.name}:?"
  text="It's gone for everyone. Messages and reactions that used it show its name instead."
  action="Delete"
  onconfirm={async () => {
    if (deleting) await customEmoji.remove(deleting.id);
  }}
/>

<style>
  h2 {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  .add {
    display: flex;
    gap: var(--space-8);
  }

  .add input {
    flex: 1;
    min-width: 0;
  }

  .picture {
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    color: var(--text-2);
  }

  .picture img {
    width: 24px;
    height: 24px;
    object-fit: contain;
  }

  .list {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    list-style: none;
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .list li {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    height: 48px;
    padding: 0 var(--space-8) 0 var(--space-16);
  }

  .list li + li {
    border-top: 1px solid var(--line);
  }

  .glyph {
    font-size: var(--font-size-lg);
  }

  .name {
    font-weight: 500;
  }

  .list .hint {
    flex: 1;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  button.icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 32px;
    height: 32px;
    padding: 0;
    border: none;
    background: none;
    color: var(--text-2);
  }

  button.icon:hover {
    background: var(--hover);
    color: var(--text);
  }
</style>
