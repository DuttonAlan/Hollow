<script lang="ts">
  import { goto } from "$app/navigation";
  import { DEFAULT_SERVER_URL, normalizeServerUrl, saveSettings, settings } from "#lib/settings.svelte.ts";
  import { session } from "#lib/session.svelte.ts";

  let serverUrl = $state(settings.serverUrl);
  let error = $state<string | null>(null);
  let busy = $state(false);

  async function submit(e: SubmitEvent) {
    e.preventDefault();
    error = null;
    busy = true;
    const url = normalizeServerUrl(serverUrl);
    try {
      const res = await fetch(`${url}/health`, { signal: AbortSignal.timeout(5000) });
      if (!res.ok) throw new Error(`it answered with HTTP ${res.status}`);
      saveSettings({ serverUrl: url });
      // A saved session for this server may exist from earlier.
      await session.restore();
      if (session.status === "signedOut") await goto("/login");
    } catch (err) {
      error = `Can't reach ${url}${err instanceof Error && err.message.startsWith("it ") ? `: ${err.message}` : ""}.`;
    } finally {
      busy = false;
    }
  }
</script>

<h1>Connect to a server</h1>

<form onsubmit={submit}>
  <div class="field">
    <label for="server-url">Server address</label>
    <input
      id="server-url"
      bind:value={serverUrl}
      placeholder={DEFAULT_SERVER_URL}
      autocomplete="url"
      aria-invalid={error ? "true" : undefined}
      required
    />
    {#if error}
      <span class="error">{error}</span>
    {:else}
      <span class="hint">Ask whoever runs your Hollow server for the address.</span>
    {/if}
  </div>
  <button type="submit" class="primary" disabled={busy || !serverUrl.trim()}>
    {busy ? "Connecting…" : "Continue"}
  </button>
</form>
