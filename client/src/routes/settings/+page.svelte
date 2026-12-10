<script lang="ts">
  import { DEFAULT_SERVER_URL, normalizeServerUrl, saveSettings, settings } from "#lib/settings.svelte.ts";

  let serverUrl = $state(settings.serverUrl);
  let check = $state<{ ok: boolean; message: string } | null>(null);

  async function testConnection() {
    check = null;
    const url = normalizeServerUrl(serverUrl);
    try {
      const res = await fetch(`${url}/health`, { signal: AbortSignal.timeout(5000) });
      check = res.ok
        ? { ok: true, message: "Server is reachable." }
        : { ok: false, message: `Server answered with HTTP ${res.status}.` };
    } catch (e) {
      check = { ok: false, message: `Could not reach ${url} (${e instanceof Error ? e.message : e}).` };
    }
  }

  function save(e: SubmitEvent) {
    e.preventDefault();
    saveSettings({ serverUrl });
    serverUrl = settings.serverUrl;
  }
</script>

<h1>Settings</h1>

<form onsubmit={save}>
  <label for="server-url">Server URL</label>
  <div class="row">
    <input id="server-url" bind:value={serverUrl} placeholder={DEFAULT_SERVER_URL} />
    <button type="button" onclick={testConnection}>Test</button>
    <button type="submit" class="primary" disabled={normalizeServerUrl(serverUrl) === settings.serverUrl}>Save</button>
  </div>
  {#if check}
    <p class:ok={check.ok} class:err={!check.ok}>{check.message}</p>
  {/if}
</form>

<style>
  h1 {
    font-size: 1.3rem;
    margin-top: 0;
  }

  form {
    max-width: 560px;
  }

  label {
    display: block;
    font-weight: 600;
    margin-bottom: 0.4rem;
  }

  .row {
    display: flex;
    gap: 0.5rem;
  }

  .row input {
    flex: 1;
  }

  .ok {
    color: var(--ok);
  }
  .err {
    color: var(--err);
  }
</style>
