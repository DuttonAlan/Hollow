<script lang="ts">
  import { goto } from "$app/navigation";
  import { errorMessage } from "#lib/api.ts";
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { activeStatus, availabilityLabel, expiryLabel } from "#lib/status.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";
  import StatusDot from "./StatusDot.svelte";

  // A person's picture, name and status, next to where their name or picture was clicked. A modal dialog, so it
  // also opens over other dialogs; clicking outside closes it.
  const WIDTH = 320;
  const GAP = 8;

  const nameId = $props.id();
  let dialog: HTMLDialogElement;
  let card = $state<HTMLDivElement>();
  let left = $state(0);
  let top = $state(0);
  let busy = $state(false);
  let error = $state<string | null>(null);

  const user = $derived(profileCard.userId ? people.get(profileCard.userId) : undefined);
  const isMe = $derived(!!user && user.id === session.user?.id);
  const status = $derived(user ? presence.status(user.id) : null);
  const custom = $derived(activeStatus(user?.customStatus));
  const call = $derived(user ? calls.of(user.id) : undefined);
  const callIn = $derived(call ? chat.get(call.conversationId) : undefined);

  $effect(() => {
    if (user && !dialog.open) {
      error = null;
      dialog.showModal();
    } else if (!user && dialog.open) {
      dialog.close();
    }
  });

  // Beside what was clicked, on the right if it fits, and always inside the window.
  $effect(() => {
    const anchor = profileCard.anchor;
    if (!user || !anchor || !card) return;
    const height = card.offsetHeight;
    const right = anchor.right + GAP;
    left = right + WIDTH <= window.innerWidth - GAP ? right : Math.max(GAP, anchor.left - GAP - WIDTH);
    top = Math.max(GAP, Math.min(anchor.top, window.innerHeight - height - GAP));
  });

  async function open(withCall: boolean) {
    if (!user || busy) return;
    busy = true;
    error = null;
    try {
      const id = await chat.openDirect(user.id);
      if (withCall) void voice.join(id);
      profileCard.close();
      await goto(`/c/${id}`);
    } catch (e) {
      error = errorMessage(e);
    } finally {
      busy = false;
    }
  }

  function onclick(e: MouseEvent) {
    // Only the backdrop is the dialog itself: the card fills all of it.
    if (e.target === dialog) profileCard.close();
  }
</script>

<svelte:window onresize={() => profileCard.close()} />

<!-- Escape closes it like any dialog; the click is only for the backdrop. -->
<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
<dialog
  bind:this={dialog}
  onclose={() => profileCard.close()}
  {onclick}
  aria-labelledby={nameId}
  style:left="{left}px"
  style:top="{top}px"
  style:width="{WIDTH}px"
>
  {#if user}
    <div class="card" bind:this={card}>
      <Avatar id={user.id} name={user.displayName} size={96} {status} />
      <div class="names">
        <h2 id={nameId}>{user.displayName}</h2>
        <span class="hint">@{user.username}</span>
      </div>

      {#if presence.known}
        <p class="availability">
          {#if status}<StatusDot {status} label={false} />{/if}
          {availabilityLabel(status)}
        </p>
      {/if}

      {#if custom}
        <div class="custom">
          {#if custom.emoji}<span class="emoji" aria-hidden="true">{custom.emoji}</span>{/if}
          <span class="custom-text">
            {#if custom.text}<span>{custom.text}</span>{:else}<span class="sr-only">{custom.emoji}</span>{/if}
            {#if custom.expiresAt}<span class="hint">{expiryLabel(custom.expiresAt)}</span>{/if}
          </span>
        </div>
      {/if}

      {#if callIn}
        <p class="call"><Icon name="speaker" size={16} /> In a call · {chat.title(callIn)}</p>
      {/if}

      {#if error}<p class="error" role="alert">{error}</p>{/if}

      <div class="actions">
        {#if isMe}
          <a
            class="button"
            href="/settings/profile"
            onclick={() => profileCard.close()}><Icon name="edit" /> Edit profile</a
          >
        {:else}
          <button onclick={() => open(false)} disabled={busy}><Icon name="chat" /> Message</button>
          <button onclick={() => open(true)} disabled={busy}><Icon name="call" /> Call</button>
        {/if}
      </div>
    </div>
  {/if}
</dialog>

<style>
  dialog {
    position: fixed;
    margin: 0;
    padding: 0;
    border: 1px solid var(--line-strong);
    border-radius: var(--radius);
    background: var(--surface-2);
    color: var(--text);
  }

  dialog::backdrop {
    background: transparent;
  }

  .card {
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: var(--space-8);
    padding: var(--space-16);
  }

  .names {
    display: flex;
    flex-direction: column;
    max-width: 100%;
    margin-top: var(--space-8);
  }

  h2 {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
  }

  .hint {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .availability,
  .call {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .custom {
    display: flex;
    align-items: flex-start;
    gap: var(--space-8);
    width: 100%;
    padding: var(--space-8);
    border-radius: var(--radius-sm);
    background: var(--surface);
  }

  .emoji {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-md);
  }

  .custom-text {
    display: flex;
    flex-direction: column;
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .error {
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .actions {
    display: flex;
    gap: var(--space-8);
    width: 100%;
    margin-top: var(--space-8);
  }

  .actions > * {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: var(--space-8);
    flex: 1;
  }

  a.button {
    height: var(--control);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    color: var(--text);
    text-decoration: none;
  }

  a.button:hover {
    border-color: var(--line-strong);
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
    white-space: nowrap;
  }
</style>
