<script lang="ts">
  import { errorMessage } from "#lib/api.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import type { User } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";

  interface Props {
    onpick: (user: User) => void;
    disabled?: boolean;
    /** Marked with a check. */
    picked?: string[];
    /** Left out of the results. */
    exclude?: string[];
    autofocus?: boolean;
  }

  let { onpick, disabled = false, picked = [], exclude = [], autofocus = false }: Props = $props();

  let query = $state("");
  let found = $state<User[]>([]);
  let searched = $state(false);
  let selected = $state(0);
  let error = $state<string | null>(null);

  const results = $derived(found.filter((u) => !exclude.includes(u.id)));

  // Search as you type, debounced. Later answers never overwrite newer ones.
  let generation = 0;
  $effect(() => {
    const q = query.trim();
    const current = ++generation;
    if (!q) {
      found = [];
      searched = false;
      error = null;
      return;
    }
    const timer = setTimeout(async () => {
      try {
        const users = await session.api<User[]>(`/users?search=${encodeURIComponent(q)}&limit=10`);
        if (current !== generation) return;
        found = users;
        selected = 0;
        searched = true;
        error = null;
      } catch (e) {
        if (current === generation) error = errorMessage(e);
      }
    }, 200);
    return () => clearTimeout(timer);
  });

  function onkeydown(e: KeyboardEvent) {
    if (e.isComposing) return;
    if (e.key === "ArrowDown" && results.length) {
      e.preventDefault();
      selected = (selected + 1) % results.length;
    } else if (e.key === "ArrowUp" && results.length) {
      e.preventDefault();
      selected = (selected - 1 + results.length) % results.length;
    } else if (e.key === "Enter") {
      // Never submits a form around it.
      e.preventDefault();
      if (results[selected] && !disabled) onpick(results[selected]);
    }
  }
</script>

<div class="search">
  <Icon name="search" />
  <!-- svelte-ignore a11y_autofocus -->
  <input
    bind:value={query}
    {onkeydown}
    placeholder="Find someone by username"
    aria-label="Username"
    autocapitalize="off"
    spellcheck="false"
    {autofocus}
  />
</div>

<ul role="listbox" aria-label="Users">
  {#each results as user, i (user.id)}
    <li role="option" aria-selected={i === selected}>
      <button type="button" class="row" class:selected={i === selected} {disabled} onclick={() => onpick(user)} onmouseenter={() => (selected = i)}>
        <Avatar id={user.id} name={user.displayName} size={32} online={presence.isOnline(user.id)} />
        <span class="names">
          <span class="display">{user.displayName}</span>
          <span class="username">@{user.username}</span>
        </span>
        {#if picked.includes(user.id)}<span class="check"><Icon name="check" /></span>{/if}
      </button>
    </li>
  {/each}
</ul>

{#if error}
  <p class="note error">{error}</p>
{:else if searched && results.length === 0}
  <p class="note">{found.length ? "Already a member." : "Nobody with that username."}</p>
{/if}

<style>
  .search {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    padding-left: var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    color: var(--text-2);
  }

  .search:focus-within {
    border-color: var(--accent);
    box-shadow: 0 0 0 1px var(--accent);
  }

  .search input {
    flex: 1;
    min-width: 0;
    border: none;
    background: none;
    color: var(--text);
  }

  .search input:focus-visible {
    border: none;
    box-shadow: none;
  }

  ul {
    margin: 0;
    padding: 0;
    list-style: none;
  }

  ul:not(:empty) {
    margin-top: var(--space-8);
  }

  .row {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 100%;
    height: 48px;
    padding: 0 var(--space-8);
    border: none;
    background: none;
    text-align: left;
    font-weight: 400;
  }

  .row.selected {
    background: var(--hover);
  }

  .names {
    display: flex;
    flex-direction: column;
    flex: 1;
    min-width: 0;
  }

  .display,
  .username {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .display {
    font-weight: 500;
  }

  .username,
  .note {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }

  .check {
    display: flex;
    color: var(--accent);
  }

  .note {
    margin-top: var(--space-16);
    text-align: center;
  }

  .note.error {
    color: var(--bad);
  }
</style>
