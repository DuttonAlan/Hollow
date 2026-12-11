<script lang="ts">
  import { disable, enable, isEnabled } from "@tauri-apps/plugin-autostart";
  import { isTauri } from "@tauri-apps/api/core";
  import { errorMessage } from "#lib/api.ts";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { isMac } from "#lib/shortcuts.ts";
  import { updates } from "#lib/updates.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";

  // The system keeps this setting, not Hollow. Null until it has been read.
  let autostart = $state<boolean | null>(null);
  let autostartError = $state<string | null>(null);

  $effect(() => {
    if (isTauri()) isEnabled().then((enabled) => (autostart = enabled), (e: unknown) => (autostartError = errorMessage(e)));
  });

  async function setAutostart(on: boolean) {
    autostartError = null;
    try {
      await (on ? enable() : disable());
      autostart = await isEnabled();
    } catch (e) {
      autostartError = errorMessage(e);
    }
  }

  const updateText = $derived.by(() => {
    switch (updates.status) {
      case "checking":
        return "Checking for a new version…";
      case "current":
        return "You have the newest version.";
      case "downloading":
        return `Downloading Hollow ${updates.version}…`;
      case "ready":
        return voice.conversationId
          ? `Hollow ${updates.version} is ready. Restart once you've left the call.`
          : `Hollow ${updates.version} is ready. Restart Hollow to use it.`;
      case "installing":
        return `Installing Hollow ${updates.version}…`;
      case "failed":
        return `Couldn't update: ${updates.error}`;
      default:
        return "Hollow looks for a new version when it starts and every few hours.";
    }
  });
</script>

<SettingsHeader
  title="App"
  description="Closing the window keeps Hollow running in the {isMac ? 'menu bar' : 'notification area'}, so messages and calls still reach you. Quit it from there."
/>

{#if isTauri()}
  <section>
    <div class="options">
      <label class="option">
        <input
          type="checkbox"
          checked={autostart ?? false}
          disabled={autostart === null}
          onchange={(e) => setAutostart(e.currentTarget.checked)}
        />
        <span class="option-text">
          Start with your computer
          <span class="hint">Hollow starts in the background when you sign in to your computer.</span>
        </span>
      </label>
    </div>
    {#if autostartError}<p class="hint error">{autostartError}</p>{/if}
  </section>
{/if}

<section>
  <h2 class="label">Updates</h2>
  {#if updates.available}
    <p class="hint" class:error={updates.status === "failed"}>{updateText}</p>
    <div class="row">
      {#if updates.status === "ready" || updates.status === "installing"}
        <button class="primary" onclick={() => updates.restart()} disabled={updates.status === "installing" || voice.conversationId !== null}>
          Restart
        </button>
      {:else}
        <button onclick={() => updates.check()} disabled={updates.status === "checking" || updates.status === "downloading"}>
          Check now
        </button>
      {/if}
    </div>
  {:else}
    <p class="hint">Only installed versions of Hollow update themselves.</p>
  {/if}
</section>
