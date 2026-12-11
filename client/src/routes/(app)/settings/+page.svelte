<script lang="ts">
  import { goto } from "$app/navigation";
  import { errorMessage } from "#lib/api.ts";
  import AudioDevices from "#lib/components/AudioDevices.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import { formatFullTime } from "#lib/format.ts";
  import { session } from "#lib/session.svelte.ts";
  import { DEFAULT_SERVER_URL, normalizeServerUrl, saveSettings, settings } from "#lib/settings.svelte.ts";
  import { MUTE_SHORTCUT } from "#lib/shortcuts.ts";
  import type { Invite } from "#lib/types.ts";

  // Server

  let serverUrl = $state(settings.serverUrl);
  let check = $state<{ ok: boolean; message: string } | null>(null);
  const serverChanged = $derived(normalizeServerUrl(serverUrl) !== settings.serverUrl);

  async function testConnection() {
    check = null;
    const url = normalizeServerUrl(serverUrl);
    try {
      const res = await fetch(`${url}/health`, { signal: AbortSignal.timeout(5000) });
      check = res.ok
        ? { ok: true, message: "Server is reachable." }
        : { ok: false, message: `Server answered with HTTP ${res.status}.` };
    } catch (e) {
      check = { ok: false, message: `Could not reach ${url} (${errorMessage(e)}).` };
    }
  }

  // Accounts belong to a server, so switching servers signs out here first.
  async function switchServer(e: SubmitEvent) {
    e.preventDefault();
    await session.logout();
    saveSettings({ serverUrl });
    await session.restore();
    if (session.status === "signedOut") await goto("/login");
  }

  // Conversation list

  const listOptions = [
    { value: "separate", label: "Separate", hint: "Groups and direct messages each get their own category." },
    { value: "together", label: "Together", hint: "Everything in one list, most recently active first." },
  ] as const;

  // Invites (admins only)

  const expiryOptions = [
    { hours: 24, label: "1 day" },
    { hours: 7 * 24, label: "7 days" },
    { hours: 30 * 24, label: "30 days" },
  ];
  let expiresInHours = $state(7 * 24);
  let invites = $state<Invite[]>([]);
  let inviteError = $state<string | null>(null);
  let copied = $state<string | null>(null);

  $effect(() => {
    if (session.user?.isAdmin) void loadInvites();
  });

  async function loadInvites() {
    try {
      invites = await session.api<Invite[]>("/invites");
    } catch (e) {
      inviteError = errorMessage(e);
    }
  }

  async function createInvite() {
    inviteError = null;
    try {
      const invite = await session.api<Invite>("/invites", { method: "POST", body: { expiresInHours } });
      invites = [invite, ...invites];
      await copy(invite.code);
    } catch (e) {
      inviteError = errorMessage(e);
    }
  }

  async function deleteInvite(invite: Invite) {
    try {
      await session.api(`/invites/${invite.id}`, { method: "DELETE" });
      invites = invites.filter((i) => i.id !== invite.id);
    } catch (e) {
      inviteError = errorMessage(e);
    }
  }

  async function copy(code: string) {
    await navigator.clipboard.writeText(code);
    copied = code;
    setTimeout(() => {
      if (copied === code) copied = null;
    }, 2000);
  }
</script>

<div class="page">
  <h1>Settings</h1>

  <section>
    <h2>Account</h2>
    <div class="row account">
      <span class="who">
        <strong>{session.user?.displayName}</strong>
        <span class="muted">@{session.user?.username}{session.user?.isAdmin ? " · Admin" : ""}</span>
      </span>
      <button onclick={() => session.logout()}>Sign out</button>
    </div>
  </section>

  <section>
    <h2 id="conversation-list">Conversation list</h2>
    <div class="options" role="radiogroup" aria-labelledby="conversation-list">
      {#each listOptions as option (option.value)}
        <label class="option">
          <input
            type="radio"
            name="conversation-list"
            value={option.value}
            checked={settings.conversationList === option.value}
            onchange={() => saveSettings({ conversationList: option.value })}
          />
          <span class="who">
            {option.label}
            <span class="muted">{option.hint}</span>
          </span>
        </label>
      {/each}
    </div>
  </section>

  <section>
    <h2>Voice calls</h2>
    <AudioDevices />
    <p class="muted">Press {MUTE_SHORTCUT} during a call to mute or unmute yourself.</p>
  </section>

  {#if session.user?.isAdmin}
    <section>
      <h2>Invites</h2>
      <p class="muted">Each code creates one account. New codes are copied to the clipboard.</p>
      <div class="row">
        <select bind:value={expiresInHours} aria-label="Valid for">
          {#each expiryOptions as option (option.hours)}
            <option value={option.hours}>Valid for {option.label}</option>
          {/each}
        </select>
        <button class="primary" onclick={createInvite}>Create invite</button>
      </div>
      {#if inviteError}<p class="err">{inviteError}</p>{/if}
      {#if invites.length}
        <ul class="invites">
          {#each invites as invite (invite.id)}
            <li>
              <code>{invite.code}</code>
              <span class="muted">{invite.expiresAt ? `Expires ${formatFullTime(invite.expiresAt)}` : "Never expires"}</span>
              <button class="icon" onclick={() => copy(invite.code)} aria-label="Copy {invite.code}" title="Copy">
                {#if copied === invite.code}<span class="copied">Copied</span>{:else}<Icon name="copy" />{/if}
              </button>
              <button class="icon" onclick={() => deleteInvite(invite)} aria-label="Delete {invite.code}" title="Delete">
                <Icon name="trash" />
              </button>
            </li>
          {/each}
        </ul>
      {/if}
    </section>
  {/if}

  <section>
    <h2>Server</h2>
    <form onsubmit={switchServer}>
      <label for="server-url">Server URL</label>
      <div class="row">
        <input id="server-url" bind:value={serverUrl} placeholder={DEFAULT_SERVER_URL} />
        <button type="button" onclick={testConnection}>Test</button>
        <button type="submit" class="primary" disabled={!serverChanged}>Switch</button>
      </div>
      {#if serverChanged}
        <p class="muted">Switching servers signs you out of this one.</p>
      {/if}
      {#if check}
        <p class:ok={check.ok} class:err={!check.ok}>{check.message}</p>
      {/if}
    </form>
  </section>

  <section>
    <h2>Developer</h2>
    <a class="row link" href="/dev/call"><Icon name="call" /> Test call</a>
  </section>
</div>

<style>
  .page {
    display: flex;
    flex-direction: column;
    gap: var(--space-32);
    max-width: 608px;
    padding: var(--space-24);
  }

  h1 {
    font-size: var(--font-size-xl);
    line-height: var(--line-height-xl);
  }

  section,
  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  h2 {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
  }

  label {
    font-weight: 500;
  }

  .row {
    display: flex;
    align-items: center;
    gap: var(--space-8);
  }

  .row input {
    flex: 1;
    min-width: 0;
  }

  .link {
    align-self: flex-start;
    height: var(--control);
  }

  .account {
    justify-content: space-between;
    padding: var(--space-8) var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .who {
    display: flex;
    flex-direction: column;
  }

  .who strong {
    font-weight: 500;
  }

  .options {
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .option {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-8) var(--space-16);
    cursor: pointer;
  }

  .option + .option {
    border-top: 1px solid var(--line);
  }

  .option .muted {
    font-weight: 400;
  }

  .option input {
    margin: 0;
  }

  select {
    height: var(--control);
    padding: 0 var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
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

  .invites code {
    font-size: var(--font-size-md);
  }

  .invites .muted {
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

  .muted,
  p {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }

  .ok {
    color: var(--ok);
  }

  .err {
    color: var(--bad);
  }
</style>
