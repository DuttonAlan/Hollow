<script lang="ts">
  import { goto } from "$app/navigation";
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import type { Conversation, User } from "#lib/types.ts";
  import Avatar from "./Avatar.svelte";
  import ConfirmDialog from "./ConfirmDialog.svelte";
  import CropDialog, { PICTURE_TYPES } from "./CropDialog.svelte";
  import Dialog from "./Dialog.svelte";
  import Icon from "./Icon.svelte";
  import UserSearch from "./UserSearch.svelte";

  // Members of a group. The owner can also rename it, change its picture and add or remove members.
  let { open = $bindable(false), conversation }: { open?: boolean; conversation: Conversation } = $props();

  let name = $state("");
  let adding = $state(false);
  let busy = $state(false);
  let error = $state<string | null>(null);
  let removing = $state<User | null>(null);
  let confirmingRemove = $state(false);
  let confirmingLeave = $state(false);
  let picking = $state<HTMLInputElement>();
  let picture = $state<File | null>(null);
  let cropping = $state(false);

  const isOwner = $derived(chat.isOwner(conversation));
  const renamed = $derived(!!name.trim() && name.trim() !== conversation.name);

  const leaveText = $derived(
    conversation.members.length === 1
      ? "You're the last member, so the group and all its messages will be deleted."
      : isOwner
        ? "You won't see its messages any more, and the member who has been here longest becomes the owner."
        : "You won't see its messages any more. Only the owner can add you again.",
  );

  let wasOpen = false;
  $effect(() => {
    if (open && !wasOpen) {
      name = conversation.name ?? "";
      adding = false;
      error = null;
    }
    wasOpen = open;
  });

  async function run(action: () => Promise<void>) {
    busy = true;
    error = null;
    try {
      await action();
    } catch (e) {
      error = (e instanceof ApiError && (e.field("name") ?? e.field("memberIds"))) || errorMessage(e);
    } finally {
      busy = false;
    }
  }

  function choose(e: Event & { currentTarget: HTMLInputElement }) {
    picture = e.currentTarget.files?.[0] ?? null;
    e.currentTarget.value = "";
    if (picture) cropping = true;
  }

  function rename(e: SubmitEvent) {
    e.preventDefault();
    if (renamed) void run(() => chat.rename(conversation.id, name.trim()));
  }

  async function leave() {
    const userId = session.user?.id;
    if (!userId) return;
    await chat.removeMember(conversation.id, userId);
    await goto("/");
  }
</script>

<Dialog bind:open title={conversation.name ?? "Group"}>
  <div class="picture">
    <Avatar id={conversation.id} name={chat.title(conversation)} size={64} group />
    {#if isOwner}
      <button onclick={() => picking?.click()}>{conversation.avatarId ? "Change picture" : "Add a picture"}</button>
      {#if conversation.avatarId}
        <button onclick={() => run(() => chat.removeGroupAvatar(conversation.id))} disabled={busy}>Remove</button>
      {/if}
      <input bind:this={picking} type="file" accept={PICTURE_TYPES} onchange={choose} hidden />
    {/if}
  </div>

  {#if isOwner}
    <form onsubmit={rename}>
      <input bind:value={name} maxlength="100" aria-label="Group name" autocomplete="off" />
      <button type="submit" disabled={busy || !renamed}>Rename</button>
    </form>
  {/if}

  {#if error}<p class="error" role="alert">{error}</p>{/if}

  <h3>{conversation.members.length} {conversation.members.length === 1 ? "member" : "members"}</h3>
  <ul>
    {#each conversation.members as member (member.id)}
      <li>
        <button class="member" onclick={(e) => profileCard.open(member.id, e)}>
          <Avatar id={member.id} name={member.displayName} size={32} status={presence.status(member.id)} />
          <span class="names">
            <span class="display">{member.displayName}{member.id === session.user?.id ? " (you)" : ""}</span>
            <span class="username">@{member.username}</span>
          </span>
        </button>
        {#if member.id === conversation.ownerId}
          <span class="owner">Owner</span>
        {:else if isOwner}
          <button
            class="remove"
            aria-label="Remove {member.displayName}"
            onclick={() => {
              removing = member;
              confirmingRemove = true;
            }}>Remove</button
          >
        {/if}
      </li>
    {/each}
  </ul>

  {#if adding && isOwner}
    <div class="add">
      <UserSearch
        onpick={(user) => run(() => chat.addMember(conversation.id, user.id))}
        exclude={conversation.members.map((m) => m.id)}
        disabled={busy}
        autofocus
      />
    </div>
  {/if}

  <div class="actions">
    {#if isOwner && !adding}
      <button onclick={() => (adding = true)}><Icon name="plus" /> Add members</button>
    {/if}
    <button onclick={() => (confirmingLeave = true)}><Icon name="leave" /> Leave group</button>
  </div>
</Dialog>

<ConfirmDialog
  bind:open={confirmingRemove}
  title="Remove {removing?.displayName ?? 'member'}?"
  text="They won't see this group's messages any more. You can add them again later."
  action="Remove"
  onconfirm={async () => {
    if (removing) await chat.removeMember(conversation.id, removing.id);
  }}
/>

<CropDialog
  bind:open={cropping}
  file={picture}
  group
  onsave={async (crop) => {
    if (picture) await chat.setGroupAvatar(conversation.id, picture, crop);
  }}
/>

<ConfirmDialog bind:open={confirmingLeave} title="Leave group?" text={leaveText} action="Leave" onconfirm={leave} />

<style>
  .picture {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    margin-bottom: var(--space-16);
  }

  .picture :global(.frame) {
    margin-right: var(--space-8);
  }

  form {
    display: flex;
    gap: var(--space-8);
    margin-bottom: var(--space-16);
  }

  form input {
    flex: 1;
    min-width: 0;
  }

  h3 {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 500;
  }

  ul {
    margin: var(--space-8) 0 0;
    padding: 0;
    list-style: none;
  }

  li {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: 48px;
  }

  .member {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex: 1;
    min-width: 0;
    height: 48px;
    padding: 0 var(--space-8);
    margin-left: calc(-1 * var(--space-8));
    border: none;
    background: none;
    text-align: left;
  }

  .member:hover {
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
  .owner {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .remove {
    padding: 0 var(--space-8);
    border-color: transparent;
    background: none;
    color: var(--accent);
  }

  .remove:hover {
    background: var(--hover);
  }

  .add {
    margin-top: var(--space-8);
  }

  .actions {
    display: flex;
    gap: var(--space-8);
    margin-top: var(--space-16);
  }

  .actions button {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: var(--space-8);
    flex: 1;
  }

  .error {
    margin-bottom: var(--space-16);
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
