<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import type { Message } from "#lib/types.ts";
  import EmojiGlyph from "./EmojiGlyph.svelte";
  import Icon from "./Icon.svelte";

  // A message's reactions, one chip per emoji in the order they were first added. A chip adds or removes the user's
  // own reaction with that emoji.
  let { message, onadd }: { message: Message; onadd: (anchor: DOMRect) => void } = $props();

  const chips = $derived.by(() => {
    const byEmoji = new Map<string, string[]>();
    for (const { emoji, userId } of message.reactions) byEmoji.set(emoji, [...(byEmoji.get(emoji) ?? []), userId]);
    return [...byEmoji].map(([emoji, userIds]) => ({ emoji, userIds, mine: chat.hasReacted(message, emoji) }));
  });

  /** "You, Jo and Sam reacted with 👍". */
  function who(emoji: string, userIds: string[]) {
    const names = userIds.map((id) => people.name(id));
    const list = names.length === 1 ? names[0] : `${names.slice(0, -1).join(", ")} and ${names.at(-1)}`;
    return `${list} reacted with ${emoji}`;
  }
</script>

{#if chips.length > 0}
  <div class="reactions">
    {#each chips as { emoji, userIds, mine } (emoji)}
      <button
        class:mine
        aria-pressed={mine}
        title={who(emoji, userIds)}
        aria-label="{who(emoji, userIds)}. {mine ? 'Remove yours' : 'Add yours'}"
        onclick={() => chat.toggleReaction(message, emoji)}
      >
        <span class="emoji"><EmojiGlyph {emoji} /></span>{userIds.length}
      </button>
    {/each}
    <button
      class="add"
      onclick={(e) => onadd(e.currentTarget.getBoundingClientRect())}
      aria-label="Add reaction"
      title="Add reaction"><Icon name="emoji" size={16} /></button
    >
  </div>
{/if}

<style>
  .reactions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-4);
    margin-top: var(--space-4);
  }

  button {
    display: inline-flex;
    align-items: center;
    gap: var(--space-4);
    height: 24px;
    padding: 0 var(--space-8);
    border-color: var(--line);
    border-radius: 12px;
    background: var(--surface-2);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .emoji {
    font-size: var(--font-size-md);
  }

  .mine {
    border-color: var(--accent);
    background: var(--accent-soft);
    color: var(--text);
  }

  button.mine:hover:not(:disabled) {
    border-color: var(--accent);
  }

  .add {
    opacity: 0;
  }

  :global(.message:hover) .add,
  .add:focus-visible {
    opacity: 1;
  }
</style>
