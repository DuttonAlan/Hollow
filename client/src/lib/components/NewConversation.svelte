<script lang="ts">
  import { goto } from "$app/navigation";
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import type { User } from "#lib/types.ts";
  import Dialog from "./Dialog.svelte";
  import Icon from "./Icon.svelte";
  import UserSearch from "./UserSearch.svelte";

  // Picking someone opens the direct conversation with them; "New group" picks several and a name first.
  let { open = $bindable(false) }: { open?: boolean } = $props();

  let group = $state(false);
  let name = $state("");
  let members = $state<User[]>([]);
  let error = $state<string | null>(null);
  let busy = $state(false);

  $effect(() => {
    if (!open) return;
    group = false;
    name = "";
    members = [];
    error = null;
  });

  async function start(create: () => Promise<string>) {
    busy = true;
    error = null;
    try {
      const id = await create();
      open = false;
      await goto(`/c/${id}`);
    } catch (e) {
      error = (e instanceof ApiError && (e.field("name") ?? e.field("memberIds"))) || errorMessage(e);
    } finally {
      busy = false;
    }
  }

  function toggle(user: User) {
    members = members.some((m) => m.id === user.id) ? members.filter((m) => m.id !== user.id) : [...members, user];
  }

  function createGroup(e: SubmitEvent) {
    e.preventDefault();
    void start(() => chat.createGroup(name.trim(), members.map((m) => m.id)));
  }
</script>

<Dialog bind:open title={group ? "New group" : "New message"}>
  {#if group}
    <form onsubmit={createGroup}>
      <label>
        Name
        <!-- svelte-ignore a11y_autofocus -->
        <input bind:value={name} maxlength="100" autocomplete="off" autofocus />
      </label>

      <div class="members">
        <span class="label">Members</span>
        {#if members.length}
          <ul aria-label="Picked members">
            {#each members as member (member.id)}
              <li>
                <button type="button" class="chip" onclick={() => toggle(member)} aria-label="Remove {member.displayName}">
                  <span>{member.displayName}</span>
                  <Icon name="close" size={16} />
                </button>
              </li>
            {/each}
          </ul>
        {/if}
        <UserSearch onpick={toggle} picked={members.map((m) => m.id)} />
      </div>

      {#if error}<p class="error" role="alert">{error}</p>{/if}

      <div class="actions">
        <button type="button" onclick={() => (group = false)}>Back</button>
        <button type="submit" class="primary" disabled={busy || !name.trim() || members.length === 0}>Create group</button>
      </div>
    </form>
  {:else}
    <UserSearch onpick={(user) => start(() => chat.openDirect(user.id))} disabled={busy} autofocus />
    {#if error}<p class="error" role="alert">{error}</p>{/if}
    <button class="new-group" onclick={() => (group = true)}><Icon name="members" /> New group</button>
  {/if}
</Dialog>

<style>
  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
  }

  label {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  label,
  .label {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  label input {
    color: var(--text);
    font-size: var(--font-size-md);
  }

  .label {
    display: block;
    margin-bottom: var(--space-4);
  }

  ul {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
    margin: 0 0 var(--space-8);
    padding: 0;
    list-style: none;
  }

  li {
    max-width: 100%;
  }

  .chip {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    max-width: 100%;
    height: 32px;
    padding: 0 var(--space-8);
    border-color: transparent;
    background: var(--accent-soft);
    color: var(--accent);
  }

  .chip span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .actions {
    display: flex;
    justify-content: space-between;
  }

  .new-group {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: var(--space-8);
    width: 100%;
    margin-top: var(--space-16);
  }

  .error {
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
