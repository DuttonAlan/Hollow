<script lang="ts">
  import { goto } from "$app/navigation";
  import { errorMessage } from "#lib/api.ts";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { session } from "#lib/session.svelte.ts";
  import { DEFAULT_SERVER_URL, normalizeServerUrl, saveSettings, settings } from "#lib/settings.svelte.ts";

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
</script>

<SettingsHeader title="Connection" description="The Hollow server this app talks to." />

<form onsubmit={switchServer}>
  <label class="label" for="server-url">Server URL</label>
  <div class="row">
    <input id="server-url" bind:value={serverUrl} placeholder={DEFAULT_SERVER_URL} />
    <button type="button" onclick={testConnection}>Test</button>
    <button type="submit" class="primary" disabled={!serverChanged}>Switch</button>
  </div>
  {#if serverChanged}
    <p class="hint">Switching servers signs you out of this one.</p>
  {/if}
  {#if check}
    <p class="hint" class:ok={check.ok} class:error={!check.ok}>{check.message}</p>
  {/if}
</form>

<style>
  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }
</style>
