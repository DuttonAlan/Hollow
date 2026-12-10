<script lang="ts">
  import { onMount } from "svelte";
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import type { Message } from "#lib/types.ts";

  // Edits a message in place. Enter saves, Shift+Enter adds a line, Escape cancels.
  let { message, onclose }: { message: Message; onclose: () => void } = $props();

  const MAX_LENGTH = 4000;
  const MAX_HEIGHT_PX = 240;

  // Start from the text as it was when editing began.
  // svelte-ignore state_referenced_locally
  let text = $state(message.content);
  let busy = $state(false);
  // Files can stand on their own, so their text may be removed.
  const canSave = $derived(!busy && (text.trim().length > 0 || message.attachments.length > 0));
  let error = $state<string | null>(null);
  let field: HTMLTextAreaElement;

  onMount(() => {
    field.focus();
    field.setSelectionRange(text.length, text.length);
  });

  $effect(() => {
    void text;
    field.style.height = "auto";
    field.style.height = `${Math.min(field.scrollHeight, MAX_HEIGHT_PX)}px`;
  });

  async function save() {
    const content = text.trim();
    if (!canSave) return;
    if (content === message.content) return onclose();
    busy = true;
    error = null;
    try {
      await chat.editMessage(message.id, content);
      onclose();
    } catch (e) {
      error = (e instanceof ApiError && e.field("content")) || errorMessage(e);
    } finally {
      busy = false;
    }
  }

  function onkeydown(e: KeyboardEvent) {
    if (e.isComposing) return;
    if (e.key === "Escape") {
      e.preventDefault();
      onclose();
    } else if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      void save();
    }
  }
</script>

<form
  onsubmit={(e) => {
    e.preventDefault();
    void save();
  }}
>
  <textarea bind:this={field} bind:value={text} {onkeydown} rows="1" maxlength={MAX_LENGTH} aria-label="Edit message"></textarea>
  {#if error}<p class="error" role="alert">{error}</p>{/if}
  <div class="actions">
    <button type="submit" class="primary" disabled={!canSave}>Save</button>
    <button type="button" onclick={onclose}>Cancel</button>
  </div>
</form>

<style>
  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    padding: var(--space-4) 0;
  }

  textarea {
    width: 100%;
    padding: var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    resize: none;
    line-height: var(--line-height-md);
  }

  textarea:focus-visible {
    outline: none;
    border-color: var(--accent);
    box-shadow: 0 0 0 1px var(--accent);
  }

  .actions {
    display: flex;
    gap: var(--space-8);
  }

  .error {
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
