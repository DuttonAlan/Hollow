<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import { inviteLinks } from "#lib/inviteLinks.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import ServerBadge from "../ServerBadge.svelte";

  // Filled in when the form was opened from an invite link; then the username is the first field to type in.
  const linkCode = inviteLinks.takeCode();
  let inviteCode = $state(linkCode ?? "");
  let fromLink = $state(linkCode !== null);
  let username = $state("");
  let displayName = $state("");
  let password = $state("");
  let fieldErrors = $state<Record<string, string[]>>({});
  let error = $state<string | null>(null);
  let busy = $state(false);

  // A link opened while this form is already showing.
  $effect(() => {
    const code = inviteLinks.takeCode();
    if (!code) return;
    inviteCode = code;
    fromLink = true;
  });

  async function submit(e: SubmitEvent) {
    e.preventDefault();
    error = null;
    fieldErrors = {};
    busy = true;
    try {
      await session.register({ inviteCode, username, displayName: displayName || username, password });
    } catch (err) {
      if (err instanceof ApiError && Object.keys(err.fieldErrors).length > 0) fieldErrors = err.fieldErrors;
      else error = errorMessage(err);
    } finally {
      busy = false;
    }
  }
</script>

{#snippet fieldError(name: string, hint?: string)}
  {#if fieldErrors[name]}
    <span class="error" id="{name}-error">{fieldErrors[name][0]}</span>
  {:else if hint}
    <span class="hint">{hint}</span>
  {/if}
{/snippet}

<h1>Create an account</h1>

<ServerBadge />

<form onsubmit={submit}>
  <div class="field">
    <label for="invite">Invite code</label>
    <!-- svelte-ignore a11y_autofocus -->
    <input
      id="invite"
      bind:value={inviteCode}
      placeholder="XXXX-XXXX-XXXX"
      autocomplete="off"
      autocapitalize="characters"
      spellcheck="false"
      aria-invalid={fieldErrors.inviteCode ? "true" : undefined}
      required
      autofocus={!fromLink}
    />
    {@render fieldError("inviteCode", fromLink ? "From your invite link." : undefined)}
  </div>
  <div class="field">
    <label for="username">Username</label>
    <!-- svelte-ignore a11y_autofocus -->
    <input
      id="username"
      autofocus={fromLink}
      bind:value={username}
      autocomplete="username"
      autocapitalize="off"
      spellcheck="false"
      minlength="3"
      maxlength="32"
      aria-invalid={fieldErrors.username ? "true" : undefined}
      required
    />
    {@render fieldError("username", "Letters, digits, '.', '_' and '-'. Friends find you by it.")}
  </div>
  <div class="field">
    <label for="display-name">Display name</label>
    <input
      id="display-name"
      bind:value={displayName}
      placeholder={username}
      autocomplete="nickname"
      maxlength="64"
      aria-invalid={fieldErrors.displayName ? "true" : undefined}
    />
    {@render fieldError("displayName")}
  </div>
  <div class="field">
    <label for="password">Password</label>
    <input
      id="password"
      type="password"
      bind:value={password}
      autocomplete="new-password"
      minlength="8"
      aria-invalid={fieldErrors.password ? "true" : undefined}
      required
    />
    {@render fieldError("password", "At least 8 characters.")}
  </div>
  {#if error}<span class="error" role="alert">{error}</span>{/if}
  <button type="submit" class="primary" disabled={busy}>{busy ? "Creating account…" : "Create account"}</button>
</form>

<p class="alt">Already have an account? <a href="/login">Sign in</a></p>
