<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { filesIn, uploads } from "#lib/uploads.svelte.ts";
  import Icon from "./Icon.svelte";
  import UploadTray from "./UploadTray.svelte";

  let { conversationId, placeholder }: { conversationId: string; placeholder: string } = $props();

  const MAX_LENGTH = 4000;
  const MAX_HEIGHT_PX = 240;

  let text = $state("");
  let field: HTMLTextAreaElement;
  let picker: HTMLInputElement;

  const files = $derived(uploads.list(conversationId));
  const uploaded = $derived(files.every((f) => f.status === "done"));
  const canSend = $derived((text.trim().length > 0 || files.length > 0) && uploaded && text.length <= MAX_LENGTH);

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
    chat.send(conversationId, text.trim(), uploads.take(conversationId));
    text = "";
  }

  // Enter sends, Shift+Enter adds a line. Enter that confirms an IME composition does neither.
  function onkeydown(e: KeyboardEvent) {
    if (e.key === "Enter" && !e.shiftKey && !e.isComposing) {
      e.preventDefault();
      send();
    }
  }

  /** Wherever the focus is, so a screenshot can be pasted right after clicking on a message. */
  function onpaste(e: ClipboardEvent) {
    const inOtherField = e.target instanceof Element && e.target !== field && e.target.closest("input, textarea");
    if (inOtherField || document.querySelector("dialog[open]")) return;
    // Office apps add a picture of the copied text. The text is what's meant then.
    const types = e.clipboardData?.types ?? [];
    if (types.includes("text/plain") && types.includes("text/html")) return;
    const pasted = filesIn(e.clipboardData);
    if (pasted.length === 0) return;
    e.preventDefault();
    uploads.add(conversationId, pasted);
    field.focus();
  }

  function onpick() {
    uploads.add(conversationId, [...(picker.files ?? [])]);
    // Picking the same file again counts as a change only if the field is empty.
    picker.value = "";
    field.focus();
  }
</script>

<svelte:window {onpaste} />

<form
  class="composer"
  onsubmit={(e) => {
    e.preventDefault();
    send();
  }}
>
  <UploadTray {conversationId} />
  <div class="row">
    <input bind:this={picker} type="file" multiple hidden onchange={onpick} />
    <button type="button" class="attach" onclick={() => picker.click()} aria-label="Attach files" title="Attach files">
      <Icon name="attach" />
    </button>
    <textarea bind:this={field} bind:value={text} {onkeydown} {placeholder} rows="1" maxlength={MAX_LENGTH} aria-label="Message"
    ></textarea>
    <button type="submit" class="send primary" disabled={!canSend} aria-label="Send" title={uploaded ? "Send (Enter)" : "Wait until all files are uploaded"}>
      <Icon name="send" />
    </button>
  </div>
</form>

<style>
  .composer {
    margin: 0 var(--space-24) var(--space-24);
    /* With the border, one line of text makes it 56px tall. */
    padding: calc(var(--space-8) - 1px);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  .row {
    display: flex;
    align-items: flex-end;
    gap: var(--space-8);
  }

  .composer:focus-within {
    border-color: var(--accent);
  }

  textarea {
    flex: 1;
    min-width: 0;
    min-height: var(--line-height-md);
    margin: var(--space-8) 0;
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

  .attach,
  .send {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
  }

  .attach {
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  .attach:hover {
    background: var(--hover);
    color: var(--text);
  }
</style>
