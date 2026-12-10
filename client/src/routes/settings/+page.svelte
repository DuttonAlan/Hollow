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
    margin-bottom: var(--space-24);
    font-size: var(--font-size-xl);
    line-height: var(--line-height-xl);
  }

  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    max-width: 560px;
  }

  label {
    font-weight: 500;
  }

  .row {
    display: flex;
    gap: var(--space-8);
  }

  .row input {
    flex: 1;
    min-width: 0;
  }

  p {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .ok {
    color: var(--ok);
  }
  .err {
    color: var(--bad);
  }
</style>
