<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { session } from "#lib/session.svelte.ts";
  import ServerBadge from "../ServerBadge.svelte";

  let username = $state("");
  let password = $state("");
  let error = $state<string | null>(null);
  let busy = $state(false);

  async function submit(e: SubmitEvent) {
    e.preventDefault();
    error = null;
    busy = true;
    try {
      await session.login(username, password);
    } catch (err) {
      error = err instanceof ApiError ? err.message : errorMessage(err);
    } finally {
      busy = false;
    }
  }
</script>

<h1>Sign in</h1>

<ServerBadge />

<form onsubmit={submit}>
  <div class="field">
    <label for="username">Username</label>
    <!-- svelte-ignore a11y_autofocus -->
    <input id="username" bind:value={username} autocomplete="username" autocapitalize="off" spellcheck="false" required autofocus />
  </div>
  <div class="field">
    <label for="password">Password</label>
    <input id="password" type="password" bind:value={password} autocomplete="current-password" required />
  </div>
  {#if error}<span class="error" role="alert">{error}</span>{/if}
  <button type="submit" class="primary" disabled={busy}>{busy ? "Signing in…" : "Sign in"}</button>
</form>

<p class="alt">Got an invite? <a href="/register">Create an account</a></p>
