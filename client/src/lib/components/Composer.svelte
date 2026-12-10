<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import Icon from "./Icon.svelte";

  let { conversationId, placeholder }: { conversationId: string; placeholder: string } = $props();

  const MAX_LENGTH = 4000;
  const MAX_HEIGHT_PX = 240;

  let text = $state("");
  let field: HTMLTextAreaElement;

  const canSend = $derived(text.trim().length > 0 && text.length <= MAX_LENGTH);

  // Grow with the text up to a limit, then scroll.
  $effect(() => {
    void text;
    field.style.height = "auto";
    field.style.height = `${Math.min(field.scrollHeight, MAX_HEIGHT_PX)}px`;
  });

  $effect(() => {
    void conversationId;
    field.focus();
  });

  function send() {
    if (!canSend) return;
    chat.send(conversationId, text.trim());
    text = "";
  }

  // Enter sends, Shift+Enter adds a line. Enter that confirms an IME composition does neither.
  function onkeydown(e: KeyboardEvent) {
    if (e.key === "Enter" && !e.shiftKey && !e.isComposing) {
      e.preventDefault();
      send();
    }
  }
</script>

<form
  class="composer"
  onsubmit={(e) => {
    e.preventDefault();
    send();
  }}
>
  <textarea bind:this={field} bind:value={text} {onkeydown} {placeholder} rows="1" maxlength={MAX_LENGTH} aria-label="Message"
  ></textarea>
  <button type="submit" class="send" disabled={!canSend} aria-label="Send" title="Send (Enter)">
    <Icon name="send" />
  </button>
</form>

<style>
  .composer {
    display: flex;
    align-items: flex-end;
    gap: var(--space-8);
    margin: 0 var(--space-24) var(--space-24);
    padding: var(--space-4) var(--space-4) var(--space-4) var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
  }

  .composer:focus-within {
    border-color: var(--line-strong);
  }

  textarea {
    flex: 1;
    min-width: 0;
    min-height: var(--line-height-md);
    margin: var(--space-4) 0 6px;
    padding: 0;
    border: none;
    outline: none;
    background: none;
    resize: none;
    line-height: var(--line-height-md);
  }

  textarea::placeholder {
    color: var(--text-2);
  }

  .send {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 32px;
    height: 32px;
    padding: 0;
    border: none;
    background: none;
    color: var(--accent);
  }

  .send:hover:not(:disabled) {
    background: var(--hover);
  }
</style>
