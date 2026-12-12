<script lang="ts">
  import { errorMessage } from "#lib/api.ts";
  import ConfirmDialog from "#lib/components/ConfirmDialog.svelte";
  import EmojiPicker from "#lib/components/EmojiPicker.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { people } from "#lib/people.svelte.ts";
  import { settings } from "#lib/settings.svelte.ts";
  import { soundboard } from "#lib/soundboard.svelte.ts";
  import { cutSound, decodeSound, MAX_SOUND_SECONDS } from "#lib/soundFiles.ts";
  import { playUrl } from "#lib/sounds.ts";
  import type { Sound } from "#lib/types.ts";

  const NAME_MAX_LENGTH = 32;

  let picking = $state<HTMLInputElement>();
  let fileName = $state("");
  let audio = $state<AudioBuffer | null>(null);
  /** Where the part to keep starts, in seconds, for files longer than the longest sound. */
  let start = $state(0);
  let name = $state("");
  let emoji = $state<string | null>(null);
  let emojiAnchor = $state<DOMRect | null>(null);
  let busy = $state(false);
  let error = $state<string | null>(null);

  let deleting = $state<Sound | null>(null);
  let confirmingDelete = $state(false);

  const latestStart = $derived(audio ? Math.max(0, audio.duration - MAX_SOUND_SECONDS) : 0);
  const length = $derived(audio ? Math.min(MAX_SOUND_SECONDS, audio.duration - start) : 0);

  async function choose(e: Event & { currentTarget: HTMLInputElement }) {
    const file = e.currentTarget.files?.[0];
    e.currentTarget.value = "";
    if (!file) return;
    error = null;
    audio = null;
    try {
      audio = await decodeSound(file);
    } catch {
      error = "This file can't be played. Try an MP3, M4A or WAV file.";
      return;
    }
    fileName = file.name;
    start = 0;
    if (!name.trim()) name = file.name.replace(/\.[^.]*$/, "").slice(0, NAME_MAX_LENGTH);
  }

  async function cut(): Promise<File | null> {
    return audio ? await cutSound(audio, start, name.trim() || "sound") : null;
  }

  async function tryCut() {
    const file = await cut();
    if (!file) return;
    const url = URL.createObjectURL(file);
    try {
      await playUrl(url, settings.soundboardVolume);
    } catch (e) {
      error = errorMessage(e);
    } finally {
      // Long enough for the longest sound to finish.
      setTimeout(() => URL.revokeObjectURL(url), (MAX_SOUND_SECONDS + 1) * 1000);
    }
  }

  async function add(e: SubmitEvent) {
    e.preventDefault();
    if (!audio || !name.trim()) return;
    busy = true;
    error = null;
    try {
      const file = await cut();
      if (file) await soundboard.create(file, name.trim(), emoji);
      audio = null;
      fileName = "";
      name = "";
      emoji = null;
    } catch (e) {
      error = errorMessage(e);
    } finally {
      busy = false;
    }
  }

  async function preview(sound: Sound) {
    error = null;
    try {
      await soundboard.preview(sound);
    } catch (e) {
      error = errorMessage(e);
    }
  }

  function seconds(value: number): string {
    return `${value.toFixed(1)} s`;
  }
</script>

<SettingsHeader
  title="Soundboard"
  description="Short sounds that anyone in a call can play to everyone in it. Anyone can add or delete them."
/>

<section>
  <h2 class="label">Add a sound</h2>
  <form class="form" onsubmit={add}>
    <div class="row">
      <button type="button" class="choose" onclick={() => picking?.click()}>
        <Icon name="music" />
        {audio ? "Choose another file" : "Choose a file"}
      </button>
      {#if audio}<span class="hint file">{fileName} · {seconds(audio.duration)}</span>{/if}
    </div>
    {#if audio}
      {#if latestStart > 0}
        <label class="trim">
          <span>Keep {seconds(length)} from {seconds(start)}</span>
          <input type="range" min="0" max={latestStart} step="0.1" bind:value={start} />
        </label>
      {/if}
      <div class="row">
        <button
          type="button"
          class="emoji"
          onclick={(e) => (emojiAnchor = e.currentTarget.getBoundingClientRect())}
          aria-label={emoji ? `Emoji: ${emoji}. Change it` : "Choose an emoji"}
          title="Emoji on its button"
        >
          {#if emoji}{emoji}{:else}<Icon name="emoji" />{/if}
        </button>
        {#if emoji}
          <button type="button" class="icon" onclick={() => (emoji = null)} aria-label="Remove the emoji" title="Remove the emoji">
            <Icon name="close" size={16} />
          </button>
        {/if}
        <input bind:value={name} placeholder="Name" aria-label="Name" maxlength={NAME_MAX_LENGTH} />
        <button type="button" onclick={tryCut}>Listen</button>
        <button class="primary" disabled={!name.trim() || busy}>Add</button>
      </div>
    {/if}
  </form>
  <input bind:this={picking} type="file" accept="audio/*" onchange={choose} hidden />
  {#if error}
    <p class="hint error" role="alert">{error}</p>
  {:else}
    <p class="hint">Any audio file the app can play. Sounds are at most {MAX_SOUND_SECONDS} seconds long.</p>
  {/if}
</section>

{#if soundboard.sounds.length > 0}
  <section>
    <h2 class="label">On this server</h2>
    <ul class="list">
      {#each soundboard.sounds as sound (sound.id)}
        <li>
          <button class="icon" onclick={() => preview(sound)} aria-label="Listen to {sound.name}" title="Listen">
            <Icon name="speaker" />
          </button>
          <span class="name">{#if sound.emoji}{sound.emoji} {/if}{sound.name}</span>
          <span class="hint">
            {seconds(sound.durationMs / 1000)}{#if sound.createdById} · Added by {people.name(sound.createdById)}{/if}
          </span>
          <button
            class="icon"
            onclick={() => {
              deleting = sound;
              confirmingDelete = true;
            }}
            aria-label="Delete {sound.name}"
            title="Delete"
          >
            <Icon name="trash" />
          </button>
        </li>
      {/each}
    </ul>
  </section>
{/if}

{#if emojiAnchor}
  <EmojiPicker
    anchor={emojiAnchor}
    label="Emoji for the sound"
    custom={false}
    onpick={(picked) => (emoji = picked)}
    onclose={() => (emojiAnchor = null)}
  />
{/if}

<ConfirmDialog
  bind:open={confirmingDelete}
  title="Delete {deleting?.name}?"
  text="It's gone from the soundboard for everyone."
  action="Delete"
  onconfirm={async () => {
    if (deleting) await soundboard.remove(deleting.id);
  }}
/>

<style>
  h2 {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  .form {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  .choose {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
  }

  .file {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .trim {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .emoji {
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    color: var(--text-2);
    font-size: var(--font-size-lg);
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
    gap: var(--space-8);
    height: 48px;
    padding: 0 var(--space-8);
  }

  .list li + li {
    border-top: 1px solid var(--line);
  }

  .name {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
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
    flex-shrink: 0;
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
