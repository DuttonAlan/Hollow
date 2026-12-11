<script lang="ts">
  import { goto } from "$app/navigation";
  import { errorMessage } from "#lib/api.ts";
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { activeStatus, statusText } from "#lib/status.ts";
  import type { User } from "#lib/types.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Avatar from "./Avatar.svelte";
  import Icon from "./Icon.svelte";

  // Everyone on the server except the user, online first. Pinned people come first within each group.
  let query = $state("");
  let busy = $state<string | null>(null);
  let error = $state<string | null>(null);

  const groups = $derived.by(() => {
    const q = query.trim().toLowerCase();
    const matching = people.others
      .filter((u) => !q || u.displayName.toLowerCase().includes(q) || u.username.includes(q))
      .sort(
        (a, b) =>
          Number(people.isPinned(b.id)) - Number(people.isPinned(a.id)) ||
          a.displayName.localeCompare(b.displayName),
      );
    const online = matching.filter((u) => presence.isOnline(u.id));
    const offline = matching.filter((u) => !presence.isOnline(u.id));
    return [
      { title: `Online · ${online.length}`, users: online },
      { title: `Offline · ${offline.length}`, users: offline },
    ].filter((g) => g.users.length > 0);
  });

  /** Opens the direct conversation, creating it first if there is none. Starts a call in it with `call`. */
  async function open(user: User, call: boolean) {
    if (busy) return;
    busy = user.id;
    error = null;
    try {
      const id = await chat.openDirect(user.id);
      if (call) void voice.join(id);
      await goto(`/c/${id}`);
    } catch (e) {
      error = `Couldn't open the conversation with ${user.displayName}: ${errorMessage(e)}`;
    } finally {
      busy = null;
    }
  }
</script>

<section class="people" aria-labelledby="people-title">
  <div class="head">
    <h2 id="people-title">People</h2>
    <label class="find">
      <Icon name="search" size={16} />
      <input
        bind:value={query}
        onkeydown={(e) => {
          if (e.key === "Escape") query = "";
        }}
        placeholder="Find someone"
        aria-label="Find someone"
        autocomplete="off"
        spellcheck="false"
      />
    </label>
  </div>

  {#if error}<p class="error" role="alert">{error}</p>{/if}

  {#each groups as group (group.title)}
    <h3>{group.title}</h3>
    <ul>
      {#each group.users as user (user.id)}
        {@const pinned = people.isPinned(user.id)}
        {@const online = presence.isOnline(user.id)}
        {@const call = calls.of(user.id)}
        {@const where = call ? chat.get(call.conversationId) : undefined}
        {@const custom = activeStatus(user.customStatus)}
        <li>
          <button class="person" onclick={(e) => profileCard.open(user.id, e)}>
            <Avatar id={user.id} name={user.displayName} status={presence.status(user.id)} />
            <span class="who">
              <span class="name" class:offline={!online}>{user.displayName}</span>
              <span class="line">
                {#if where}
                  <Icon name="speaker" size={16} />
                  In a call · {chat.title(where)}
                {:else if custom}
                  {statusText(custom)}
                {:else}
                  @{user.username}
                {/if}
              </span>
            </span>
          </button>
          <button
            class="icon"
            class:pinned
            onclick={() => people.setPinned(user.id, !pinned)}
            aria-label="{pinned ? 'Unpin' : 'Pin'} {user.displayName}"
            aria-pressed={pinned}
            title={pinned ? "Unpin" : "Pin"}
          >
            <Icon name="star" />
          </button>
          <button
            class="icon"
            onclick={() => open(user, false)}
            disabled={busy === user.id}
            aria-label="Message {user.displayName}"
            title="Message"
          >
            <Icon name="chat" />
          </button>
          <button
            class="icon"
            onclick={() => open(user, true)}
            disabled={busy === user.id}
            aria-label="Call {user.displayName}"
            title="Call"
          >
            <Icon name="call" />
          </button>
        </li>
      {/each}
    </ul>
  {:else}
    <p class="empty">{query.trim() ? "Nobody matches." : "Nobody else is here yet."}</p>
  {/each}

  {#if session.user?.isAdmin}
    <a class="invite" href="/settings/invites"><Icon name="plus" /> Invite a friend</a>
  {/if}
</section>

<style>
  .people {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    min-width: 0;
  }

  .head {
    display: flex;
    align-items: center;
    gap: var(--space-16);
  }

  h2 {
    flex: 1;
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  .find {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 200px;
    height: var(--control);
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    color: var(--text-2);
  }

  .find:focus-within {
    box-shadow: 0 0 0 1px var(--accent);
  }

  .find input,
  .find input:focus-visible {
    flex: 1;
    min-width: 0;
    padding: 0;
    border: none;
    background: none;
    box-shadow: none;
    color: var(--text);
  }

  h3 {
    padding-top: var(--space-8);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 400;
    letter-spacing: normal;
  }

  ul {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    list-style: none;
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  li {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    height: 64px;
    padding: 0 var(--space-8) 0 var(--space-16);
  }

  li + li {
    border-top: 1px solid var(--line);
  }

  .person {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    flex: 1;
    min-width: 0;
    height: auto;
    padding: 0;
    border: none;
    background: none;
    text-align: left;
  }

  .person:hover .name {
    text-decoration: underline;
  }

  .who {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
  }

  .name,
  .line {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .name {
    font-weight: 500;
  }

  .name.offline {
    color: var(--text-2);
  }

  .line {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .line :global(svg) {
    color: var(--accent);
  }

  .icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--text-2);
  }

  .icon:hover:not(:disabled) {
    border-color: transparent;
    background: var(--hover);
    color: var(--text);
  }

  .icon.pinned,
  .icon.pinned:hover {
    color: var(--accent);
  }

  .icon.pinned :global(svg) {
    fill: currentColor;
  }

  .invite {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    align-self: flex-start;
    height: var(--control);
    margin-top: var(--space-8);
    padding: 0 var(--space-16) 0 var(--space-8);
    border-radius: var(--radius-sm);
    font-weight: 500;
    text-decoration: none;
  }

  .invite:hover {
    background: var(--hover);
  }

  .empty {
    padding: var(--space-8) 0;
    color: var(--text-2);
  }

  .error {
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
