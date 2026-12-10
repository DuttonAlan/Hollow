<script lang="ts">
  import { goto } from "$app/navigation";
  import { errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import type { User } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";

  let { open = $bindable(false) }: { open?: boolean } = $props();

  let dialog: HTMLDialogElement;
  let query = $state("");
  let results = $state<User[]>([]);
  let searched = $state(false);
  let selected = $state(0);
  let error = $state<string | null>(null);
  let busy = $state(false);

  $effect(() => {
    if (open && !dialog.open) {
      query = "";
      results = [];
      searched = false;
      error = null;
      dialog.showModal();
    } else if (!open && dialog.open) {
      dialog.close();
    }
  });

  // Search as you type, debounced. Later answers never overwrite newer ones.
  let generation = 0;
  $effect(() => {
    const q = query.trim();
    const current = ++generation;
    if (!q) {
      results = [];
      searched = false;
      return;
    }
    const timer = setTimeout(async () => {
      try {
        const users = await session.api<User[]>(`/users?search=${encodeURIComponent(q)}&limit=10`);
        if (current !== generation) return;
        results = users;
        selected = 0;
        searched = true;
        error = null;
      } catch (e) {
        if (current === generation) error = errorMessage(e);
      }
    }, 200);
    return () => clearTimeout(timer);
  });

  async function start(user: User) {
    busy = true;
    error = null;
    try {
      const id = await chat.openDirect(user.id);
      open = false;
      await goto(`/c/${id}`);
    } catch (e) {
      error = errorMessage(e);
    } finally {
      busy = false;
    }
  }

  function onkeydown(e: KeyboardEvent) {
    if (e.key === "ArrowDown" && results.length) {
      e.preventDefault();
      selected = (selected + 1) % results.length;
    } else if (e.key === "ArrowUp" && results.length) {
      e.preventDefault();
      selected = (selected - 1 + results.length) % results.length;
    } else if (e.key === "Enter" && results[selected]) {
      e.preventDefault();
      void start(results[selected]);
    }
  }
</script>

<dialog bind:this={dialog} onclose={() => (open = false)} aria-labelledby="new-conversation-title">
  <header>
    <h2 id="new-conversation-title">New message</h2>
    <button class="icon" onclick={() => (open = false)} aria-label="Close"><Icon name="close" /></button>
  </header>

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
      autofocus
    />
  </div>

  <ul role="listbox" aria-label="Users">
    {#each results as user, i (user.id)}
      <li role="option" aria-selected={i === selected}>
        <button class="row" class:selected={i === selected} disabled={busy} onclick={() => start(user)} onmouseenter={() => (selected = i)}>
          <Avatar name={user.displayName} size={32} />
          <span class="names">
            <span class="display">{user.displayName}</span>
            <span class="username">@{user.username}</span>
          </span>
        </button>
      </li>
    {/each}
  </ul>

  {#if error}
    <p class="note error">{error}</p>
  {:else if searched && results.length === 0}
    <p class="note">Nobody with that username.</p>
  {/if}
</dialog>

<style>
  dialog {
    width: min(440px, calc(100vw - var(--space-48)));
    margin: 15vh auto auto;
    padding: var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface);
    color: var(--text);
  }

  dialog::backdrop {
    background: color-mix(in srgb, var(--bg) 70%, transparent);
  }

  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    margin-bottom: var(--space-16);
  }

  h2 {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
  }

  button.icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: var(--control);
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  button.icon:hover {
    background: var(--hover);
    color: var(--text);
  }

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
    min-width: 0;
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

  .note {
    margin-top: var(--space-16);
    text-align: center;
  }

  .note.error {
    color: var(--bad);
  }
</style>
