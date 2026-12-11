<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { setStatus } from "#lib/profile.ts";
  import { session } from "#lib/session.svelte.ts";
  import { activeStatus, clearAfterChoices, commonEmoji, expiryLabel, lastGrapheme, suggestions } from "#lib/status.ts";
  import Dialog from "./Dialog.svelte";

  // The signed-in user's custom status: an emoji, a text or both, and when it clears itself.
  let { open = $bindable(false) }: { open?: boolean } = $props();

  /** The choice that keeps the expiry the status has. */
  const KEEP = -1;
  const TEXT_MAX_LENGTH = 128;
  const EMOJI = /\p{Extended_Pictographic}|\p{Regional_Indicator}/u;

  let emoji = $state("");
  let text = $state("");
  let clearAfter = $state(0);
  let picking = $state(false);
  let busy = $state(false);
  let error = $state<string | null>(null);

  const current = $derived(activeStatus(session.user?.customStatus));
  const empty = $derived(!emoji && !text.trim());

  let wasOpen = false;
  $effect(() => {
    if (open && !wasOpen) {
      emoji = current?.emoji ?? "";
      text = current?.text ?? "";
      clearAfter = current?.expiresAt ? KEEP : 0;
      picking = false;
      error = null;
    }
    wasOpen = open;
  });

  /** Keeps only the newest emoji typed or picked with the system's emoji panel. */
  function oninput(e: Event & { currentTarget: HTMLInputElement }) {
    const typed = lastGrapheme(e.currentTarget.value);
    emoji = EMOJI.test(typed) ? typed : "";
    e.currentTarget.value = emoji;
  }

  async function save(e: SubmitEvent) {
    e.preventDefault();
    if (!session.user) return;
    const expiresAt = clearAfter === KEEP ? (current?.expiresAt ?? null) : clearAfterChoices[clearAfter].at()?.toISOString();
    await submit(emoji || null, text.trim() || null, expiresAt ?? null);
  }

  async function submit(newEmoji: string | null, newText: string | null, expiresAt: string | null) {
    if (!session.user) return;
    busy = true;
    error = null;
    try {
      await setStatus({ availability: session.user.availability, emoji: newEmoji, text: newText, expiresAt });
      open = false;
    } catch (e) {
      error =
        (e instanceof ApiError && (e.field("emoji") ?? e.field("text") ?? e.field("expiresAt"))) || errorMessage(e);
    } finally {
      busy = false;
    }
  }
</script>

<Dialog bind:open title="Set a status">
  <form onsubmit={save}>
    <div class="fields">
      <input
        class="emoji"
        value={emoji}
        {oninput}
        onclick={() => (picking = !picking)}
        placeholder="🙂"
        aria-label="Emoji"
        aria-expanded={picking}
        autocomplete="off"
      />
      <!-- svelte-ignore a11y_autofocus -->
      <input
        class="text"
        bind:value={text}
        maxlength={TEXT_MAX_LENGTH}
        placeholder="What's happening?"
        aria-label="Status"
        autocomplete="off"
        autofocus
      />
    </div>

    {#if picking}
      <div class="picker" role="group" aria-label="Emoji">
        {#each commonEmoji as choice (choice)}
          <button
            type="button"
            class:chosen={choice === emoji}
            onclick={() => {
              emoji = choice;
              picking = false;
            }}
            aria-label={choice}>{choice}</button
          >
        {/each}
      </div>
      <p class="hint">Any other emoji can be typed into the emoji field.</p>
    {/if}

    {#if empty}
      <ul class="suggestions">
        {#each suggestions as suggestion (suggestion.text)}
          <li>
            <button
              type="button"
              onclick={() => {
                emoji = suggestion.emoji;
                text = suggestion.text;
              }}><span aria-hidden="true">{suggestion.emoji}</span> {suggestion.text}</button
            >
          </li>
        {/each}
      </ul>
    {/if}

    <label class="clear-after">
      <span>Clear after</span>
      <select bind:value={clearAfter}>
        {#if current?.expiresAt}<option value={KEEP}>{expiryLabel(current.expiresAt)}</option>{/if}
        {#each clearAfterChoices as choice, i (choice.label)}
          <option value={i}>{choice.label}</option>
        {/each}
      </select>
    </label>

    {#if error}<p class="error" role="alert">{error}</p>{/if}

    <div class="actions">
      {#if current}
        <button type="button" onclick={() => submit(null, null, null)} disabled={busy}>Clear status</button>
      {/if}
      <button type="submit" class="primary" disabled={busy || empty}>Save</button>
    </div>
  </form>
</Dialog>

<style>
  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
  }

  .fields {
    display: flex;
    gap: var(--space-8);
  }

  input.emoji {
    width: var(--control);
    padding: 0;
    text-align: center;
    cursor: pointer;
  }

  input.text {
    flex: 1;
    min-width: 0;
  }

  .picker {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(var(--control), 1fr));
    gap: var(--space-4);
    margin-bottom: calc(-1 * var(--space-8));
  }

  .picker button {
    padding: 0;
    border-color: transparent;
    background: none;
    font-size: var(--font-size-lg);
  }

  .picker button:hover,
  .picker button.chosen {
    background: var(--hover);
  }

  .hint {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .suggestions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .clear-after {
    display: flex;
    align-items: center;
    gap: var(--space-16);
  }

  .clear-after span {
    flex-shrink: 0;
    font-weight: 500;
  }

  select {
    flex: 1;
    height: var(--control);
    padding: 0 var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
  }

  .error {
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    gap: var(--space-8);
  }
</style>
