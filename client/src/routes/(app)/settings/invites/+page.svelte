<script lang="ts">
  import { errorMessage } from "#lib/api.ts";
  import Icon from "#lib/components/Icon.svelte";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { formatFullTime } from "#lib/format.ts";
  import { inviteLinkUrl } from "#lib/inviteLinks.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { settings } from "#lib/settings.svelte.ts";
  import type { Invite } from "#lib/types.ts";

  const expiryOptions = [
    { hours: 24, label: "1 day" },
    { hours: 7 * 24, label: "7 days" },
    { hours: 30 * 24, label: "30 days" },
  ];
  let expiresInHours = $state(7 * 24);
  let invites = $state<Invite[]>([]);
  let error = $state<string | null>(null);
  let copied = $state<string | null>(null);

  $effect(() => {
    if (session.user?.isAdmin) void load();
  });

  async function load() {
    try {
      invites = await session.api<Invite[]>("/invites");
    } catch (e) {
      error = errorMessage(e);
    }
  }

  async function create() {
    error = null;
    try {
      const invite = await session.api<Invite>("/invites", { method: "POST", body: { expiresInHours } });
      invites = [invite, ...invites];
      await copy(invite);
    } catch (e) {
      error = errorMessage(e);
    }
  }

  async function remove(invite: Invite) {
    try {
      await session.api(`/invites/${invite.id}`, { method: "DELETE" });
      invites = invites.filter((i) => i.id !== invite.id);
    } catch (e) {
      error = errorMessage(e);
    }
  }

  // The link, which opens Hollow with this server and the code filled in. Its page shows the code too.
  async function copy(invite: Invite) {
    await navigator.clipboard.writeText(inviteLinkUrl(settings.serverUrl, invite.code));
    copied = invite.id;
    setTimeout(() => {
      if (copied === invite.id) copied = null;
    }, 2000);
  }
</script>

<SettingsHeader
  title="Invites"
  description="An invite link opens Hollow with this server and its code filled in. Each one creates one account. New links are copied to the clipboard."
/>

{#if session.user?.isAdmin}
  <section>
    <div class="row">
      <select bind:value={expiresInHours} aria-label="Valid for">
        {#each expiryOptions as option (option.hours)}
          <option value={option.hours}>Valid for {option.label}</option>
        {/each}
      </select>
      <button class="primary create" onclick={create}>Create invite</button>
    </div>
    {#if error}<p class="hint error">{error}</p>{/if}
    {#if invites.length}
      <ul class="invites">
        {#each invites as invite (invite.id)}
          <li>
            <code>{invite.code}</code>
            <span class="hint">{invite.expiresAt ? `Expires ${formatFullTime(invite.expiresAt)}` : "Never expires"}</span>
            <button class="icon" onclick={() => copy(invite)} aria-label="Copy link for {invite.code}" title="Copy link">
              {#if copied === invite.id}<span class="copied">Copied</span>{:else}<Icon name="copy" />{/if}
            </button>
            <button class="icon" onclick={() => remove(invite)} aria-label="Delete {invite.code}" title="Delete">
              <Icon name="trash" />
            </button>
          </li>
        {/each}
      </ul>
    {/if}
  </section>
{:else}
  <p class="hint">Only admins can invite people to this server.</p>
{/if}

<style>
  .create {
    flex-shrink: 0;
  }

  .invites {
    display: flex;
    flex-direction: column;
    margin: 0;
    padding: 0;
    list-style: none;
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .invites li {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    height: 48px;
    padding: 0 var(--space-8) 0 var(--space-16);
  }

  .invites li + li {
    border-top: 1px solid var(--line);
  }

  .invites .hint {
    flex: 1;
  }

  button.icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    min-width: 32px;
    height: 32px;
    padding: 0 var(--space-4);
    border: none;
    background: none;
    color: var(--text-2);
  }

  button.icon:hover {
    background: var(--hover);
    color: var(--text);
  }

  .copied {
    font-size: var(--font-size-sm);
    color: var(--ok);
  }
</style>
