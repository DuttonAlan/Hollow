<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { mentionQuery } from "#lib/mentions.ts";
  import { people } from "#lib/people.svelte.ts";
  import { replies } from "#lib/replies.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { typing, typingText } from "#lib/typing.svelte.ts";
  import type { User } from "#lib/types.ts";
  import { filesIn, uploads } from "#lib/uploads.svelte.ts";
  import Avatar from "./Avatar.svelte";
  import EmojiPicker from "./EmojiPicker.svelte";
  import Icon from "./Icon.svelte";
  import UploadTray from "./UploadTray.svelte";

  let { conversationId, placeholder }: { conversationId: string; placeholder: string } = $props();

  const MAX_LENGTH = 4000;
  const MAX_HEIGHT_PX = 240;
  const MAX_SUGGESTIONS = 6;

  let text = $state("");
  let field: HTMLTextAreaElement;
  let picker: HTMLInputElement;
  let emojiAnchor = $state<DOMRect | null>(null);
  /** Where the caret was before the emoji picker took the focus. */
  let selection = { start: 0, end: 0 };
  /** The @query being typed, and which suggestion is selected. */
  let mention = $state<{ start: number; query: string } | null>(null);
  let selected = $state(0);
  /** Escape hides the suggestions for this @ until another one is typed. */
  let dismissedAt = $state<number | null>(null);

  const files = $derived(uploads.list(conversationId));
  const uploaded = $derived(files.every((f) => f.status === "done"));
  const canSend = $derived((text.trim().length > 0 || files.length > 0) && uploaded && text.length <= MAX_LENGTH);
  const replyTo = $derived(replies.to(conversationId));
  const thread = $derived(chat.threads[conversationId]);
  const typingNames = $derived(
    typing.in(conversationId).map((id) => people.get(id)?.displayName ?? chat.users[id]?.displayName ?? "Someone"),
  );

  /** Members other than the user whose username or display name has a word starting with the query. */
  const suggestions = $derived.by((): User[] => {
    if (!mention || mention.start === dismissedAt) return [];
    const q = mention.query;
    const members = chat.get(conversationId)?.members.filter((m) => m.id !== session.user?.id) ?? [];
    const matches = (u: User) =>
      u.username.startsWith(q) || u.displayName.toLowerCase().split(/\s+/).some((w) => w.startsWith(q));
    return members
      .filter(matches)
      .sort((a, b) => Number(!b.username.startsWith(q)) - Number(!a.username.startsWith(q)))
      .slice(0, MAX_SUGGESTIONS);
  });

  // Grow with the text up to a limit, then scroll.
  $effect(() => {
    void text;
    field.style.height = "auto";
    field.style.height = `${Math.min(field.scrollHeight, MAX_HEIGHT_PX)}px`;
  });

  $effect(() => {
    void conversationId;
    void replies.started;
    field.focus();
  });

  // The answered message was deleted.
  $effect(() => {
    if (replyTo && thread?.loaded && !thread.messages.some((m) => m.id === replyTo.id)) replies.cancel(conversationId);
  });

  function send() {
    if (!canSend) return;
    chat.send(conversationId, text.trim(), uploads.take(conversationId), replyTo ?? null);
    replies.cancel(conversationId);
    typing.sent(conversationId);
    text = "";
    mention = null;
  }

  function oninput() {
    if (text.trim()) typing.typed(conversationId);
    updateMention();
  }

  function updateMention() {
    const caret = field.selectionStart === field.selectionEnd ? field.selectionStart : -1;
    const found = caret >= 0 ? mentionQuery(text, caret) : null;
    if (found?.start !== mention?.start) selected = 0;
    if (found?.start !== dismissedAt) dismissedAt = null;
    mention = found;
  }

  function complete(user: User) {
    if (!mention) return;
    const end = mention.start + 1 + mention.query.length;
    field.setRangeText(`@${user.username} `, mention.start, end, "end");
    text = field.value;
    mention = null;
    field.focus();
  }

  // Enter sends, Shift+Enter adds a line. Enter that confirms an IME composition does neither.
  function onkeydown(e: KeyboardEvent) {
    if (e.isComposing) return;
    if (suggestions.length > 0) {
      if (e.key === "ArrowDown" || e.key === "ArrowUp") {
        e.preventDefault();
        const step = e.key === "ArrowDown" ? 1 : -1;
        selected = (selected + step + suggestions.length) % suggestions.length;
        return;
      }
      if (e.key === "Enter" || e.key === "Tab") {
        e.preventDefault();
        complete(suggestions[selected]);
        return;
      }
      if (e.key === "Escape") {
        e.preventDefault();
        dismissedAt = mention?.start ?? null;
        return;
      }
    }
    if (e.key === "Escape" && replyTo) {
      e.preventDefault();
      replies.cancel(conversationId);
    } else if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      send();
    }
  }

  function openEmoji(e: MouseEvent) {
    selection = { start: field.selectionStart, end: field.selectionEnd };
    emojiAnchor = (e.currentTarget as HTMLElement).getBoundingClientRect();
  }

  function insertEmoji(emoji: string) {
    field.focus();
    field.setRangeText(emoji, selection.start, selection.end, "end");
    text = field.value;
    typing.typed(conversationId);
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
  <p class="typing" aria-live="polite">{typingText(typingNames)}</p>
  {#if suggestions.length > 0}
    <ul class="suggestions" role="listbox" aria-label="People to mention">
      {#each suggestions as user, i (user.id)}
        <li role="option" aria-selected={i === selected}>
          <button
            type="button"
            class:selected={i === selected}
            onclick={() => complete(user)}
            onmouseenter={() => (selected = i)}
            tabindex="-1"
          >
            <Avatar id={user.id} name={user.displayName} size={24} />
            <span class="display">{user.displayName}</span>
            <span class="username">@{user.username}</span>
          </button>
        </li>
      {/each}
    </ul>
  {/if}
  {#if replyTo}
    <div class="replying">
      <Icon name="reply" size={16} />
      <span>Replying to <strong>{people.get(replyTo.authorId)?.displayName ?? chat.users[replyTo.authorId]?.displayName ?? "Unknown"}</strong></span>
      <button type="button" class="cancel" onclick={() => replies.cancel(conversationId)} aria-label="Cancel reply" title="Cancel reply (Escape)">
        <Icon name="close" size={16} />
      </button>
    </div>
  {/if}
  <UploadTray {conversationId} />
  <div class="row">
    <input bind:this={picker} type="file" multiple hidden onchange={onpick} />
    <button type="button" class="tool" onclick={() => picker.click()} aria-label="Attach files" title="Attach files">
      <Icon name="attach" />
    </button>
    <textarea
      bind:this={field}
      bind:value={text}
      {onkeydown}
      {oninput}
      onclick={updateMention}
      onkeyup={(e) => {
        // The caret moved without changing the text.
        if (e.key.startsWith("Arrow") || e.key === "Home" || e.key === "End") updateMention();
      }}
      {placeholder}
      rows="1"
      maxlength={MAX_LENGTH}
      aria-label="Message"
    ></textarea>
    <button type="button" class="tool" onclick={openEmoji} aria-label="Emoji" title="Emoji">
      <Icon name="emoji" />
    </button>
    <button type="submit" class="send primary" disabled={!canSend} aria-label="Send" title={uploaded ? "Send (Enter)" : "Wait until all files are uploaded"}>
      <Icon name="send" />
    </button>
  </div>
</form>

{#if emojiAnchor}
  <EmojiPicker anchor={emojiAnchor} onpick={insertEmoji} onclose={() => (emojiAnchor = null)} />
{/if}

<style>
  .composer {
    position: relative;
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

  /* In the space below the last message, so it doesn't move the messages. */
  .typing {
    position: absolute;
    bottom: 100%;
    left: var(--space-8);
    height: var(--space-24);
    overflow: hidden;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--space-24);
    white-space: nowrap;
  }

  .suggestions {
    position: absolute;
    bottom: calc(100% + var(--space-8));
    left: 0;
    right: 0;
    z-index: 1;
    margin: 0;
    padding: var(--space-8);
    border: 1px solid var(--line-strong);
    border-radius: var(--radius);
    background: var(--surface-2);
    list-style: none;
  }

  .suggestions button {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 100%;
    padding: 0 var(--space-8);
    border: none;
    background: none;
    text-align: left;
  }

  .suggestions button.selected {
    background: var(--hover);
  }

  .display {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .username {
    color: var(--text-2);
    font-size: var(--font-size-sm);
  }

  .replying {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    padding: 0 var(--space-8) var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .replying strong {
    color: var(--text);
    font-weight: 600;
  }

  .cancel {
    display: flex;
    align-items: center;
    justify-content: center;
    width: var(--space-24);
    height: var(--space-24);
    margin-left: auto;
    padding: 0;
    border: none;
    background: none;
    color: var(--text-2);
  }

  .cancel:hover {
    color: var(--text);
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

  .tool,
  .send {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
  }

  .tool {
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  .tool:hover {
    background: var(--hover);
    color: var(--text);
  }
</style>
