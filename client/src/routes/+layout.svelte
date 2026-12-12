<script lang="ts">
  import "@fontsource-variable/rubik";
  import "../app.css";
  import { goto } from "$app/navigation";
  import { page } from "$app/state";
  import { isTauri } from "@tauri-apps/api/core";
  import { openUrl } from "@tauri-apps/plugin-opener";
  import { onMount } from "svelte";
  import { applyAppearance } from "#lib/appearance.ts";
  import ConfirmDialog from "#lib/components/ConfirmDialog.svelte";
  import { formatServer } from "#lib/format.ts";
  import { inviteLinks } from "#lib/inviteLinks.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { hasSavedServer, settings } from "#lib/settings.svelte.ts";
  import { updates } from "#lib/updates.svelte.ts";

  let { children } = $props();

  const signedOutRoute = $derived(page.route.id?.startsWith("/(auth)") ?? false);

  $effect(() => applyAppearance(settings.appearance));

  // Once per app start. Changing servers restores explicitly (server screen, settings).
  onMount(() => {
    void session.restore();
    updates.start();
    void inviteLinks.start();
  });

  // An invite link for the server the user is signed in to needs nothing: Hollow is in front already. Signed out, it
  // switches at once; signed in to another server, it asks first, because that signs the user out there.
  const invite = $derived(session.status === "loading" ? null : inviteLinks.pending);
  const confirmingInvite = $derived(invite !== null && session.status !== "signedOut" && invite.server !== settings.serverUrl);
  $effect(() => {
    if (!invite || confirmingInvite) return;
    if (session.status === "signedOut") void inviteLinks.accept();
    else inviteLinks.dismiss();
  });

  // Signed-out users only see the server, login and register screens; signed-in users never do.
  $effect(() => {
    if (session.status === "signedOut" && !signedOutRoute) void goto(hasSavedServer() ? "/login" : "/server");
    if (session.status === "signedIn" && signedOutRoute) void goto("/");
  });

  // Links in messages open in the system browser instead of replacing the app.
  function openExternal(e: MouseEvent) {
    const link = (e.target as Element | null)?.closest?.("a[target='_blank']") as HTMLAnchorElement | null;
    if (!link || !/^https?:|^mailto:/i.test(link.href)) return;
    e.preventDefault();
    if (isTauri()) void openUrl(link.href);
    else window.open(link.href, "_blank", "noopener");
  }

  // A file dropped where nothing takes it would otherwise open in place of the app.
  function refuseFiles(e: DragEvent) {
    if (e.defaultPrevented || !e.dataTransfer?.types.includes("Files")) return;
    e.preventDefault();
    e.dataTransfer.dropEffect = "none";
  }
</script>

<svelte:document onclick={openExternal} />
<svelte:window ondragover={refuseFiles} ondrop={refuseFiles} />

{#if session.status === "loading"}
  <div class="splash"></div>
{:else if session.status === "unreachable"}
  <div class="splash">
    <div class="card">
      <h1>Can't reach the server</h1>
      <p>{settings.serverUrl} isn't answering. Your messages are still there once it's back.</p>
      <div class="actions">
        <button onclick={() => session.logout()}>Sign out</button>
        <button class="primary" onclick={() => session.restore()}>Try again</button>
      </div>
    </div>
  </div>
{:else if (session.status === "signedIn") !== signedOutRoute}
  {@render children()}
{/if}

<ConfirmDialog
  bind:open={() => confirmingInvite, (open) => {
    if (!open) inviteLinks.dismiss();
  }}
  title="Join {formatServer(invite?.server ?? '')}?"
  text="Opening this invite signs you out of {formatServer(settings.serverUrl)}. You can switch back under Settings → Connection."
  action="Join"
  onconfirm={() => inviteLinks.accept()}
/>

<style>
  .splash {
    display: flex;
    align-items: center;
    justify-content: center;
    height: 100vh;
    padding: var(--space-24);
    background: var(--bg);
  }

  .card {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
    width: 100%;
    max-width: 400px;
    padding: var(--space-32);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface);
  }

  h1 {
    font-size: var(--font-size-xl);
    line-height: var(--line-height-xl);
  }

  p {
    color: var(--text-2);
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    gap: var(--space-8);
  }
</style>
