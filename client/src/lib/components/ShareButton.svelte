<script lang="ts">
  import { canShareAudio, canShareScreen, screens } from "#lib/screens.svelte.ts";
  import { saveSettings, settings, type ShareQuality } from "#lib/settings.svelte.ts";
  import { isMac } from "#lib/shortcuts.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Dialog from "./Dialog.svelte";
  import Icon from "./Icon.svelte";

  // Shares the user's screen after asking for the quality, or stops sharing it.
  const uid = $props.id();
  let choosing = $state(false);

  const label = $derived(screens.sharing ? "Stop sharing your screen" : "Share your screen");

  const qualities: { value: ShareQuality; label: string; hint: string }[] = [
    { value: "720p30", label: "720p, 30 fps", hint: "For slow connections. Uploads up to 3 Mbit/s." },
    { value: "1080p30", label: "1080p, 30 fps", hint: "Sharp text. Uploads up to 6 Mbit/s." },
    { value: "1080p60", label: "1080p, 60 fps", hint: "Smooth games and videos. Uploads up to 10 Mbit/s." },
  ];

  function start() {
    void screens.start();
    choosing = false;
  }
</script>

{#if canShareScreen}
  <button
    class="share"
    class:sharing={screens.sharing}
    onclick={() => (screens.sharing ? screens.stop() : (choosing = true))}
    disabled={!screens.sharing && (screens.starting || voice.status !== "connected")}
    aria-label={label}
    title={label}
  >
    <Icon name={screens.sharing ? "screenOff" : "screen"} />
  </button>

  <Dialog bind:open={choosing} title="Share your screen">
    <div class="content">
      <div class="options" role="radiogroup" aria-label="Quality">
        {#each qualities as quality (quality.value)}
          <label class="option">
            <input
              type="radio"
              name="{uid}-quality"
              value={quality.value}
              checked={settings.shareQuality === quality.value}
              onchange={() => saveSettings({ shareQuality: quality.value })}
            />
            <span>
              {quality.label}
              <span class="hint">{quality.hint}</span>
            </span>
          </label>
        {/each}
      </div>
      {#if canShareAudio}
        <label class="option audio">
          <input
            type="checkbox"
            checked={settings.shareAudio}
            onchange={(e) => saveSettings({ shareAudio: e.currentTarget.checked })}
          />
          <span>
            Share system audio
            <span class="hint">Others hear what your computer plays, except this call. Also turn it on in the next step.</span>
          </span>
        </label>
      {/if}
      {#if isMac}
        <p class="hint">
          If you can't choose a screen next, allow Hollow under System Settings → Privacy & Security → Screen Recording.
        </p>
      {/if}
      <button class="primary" onclick={start} disabled={voice.status !== "connected"}>Choose screen or window</button>
    </div>
  </Dialog>
{/if}

<style>
  .share {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex: 1;
    min-width: var(--space-64);
    padding: 0;
    background: none;
  }

  .share:hover:not(:disabled) {
    background: var(--hover);
  }

  .sharing {
    color: var(--accent);
  }

  .content {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
  }

  .options,
  .audio {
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

  .option input {
    flex-shrink: 0;
    margin: 0;
  }

  .option > span {
    display: flex;
    flex-direction: column;
  }

  .hint {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
