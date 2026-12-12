<script lang="ts">
  import AudioDevices from "#lib/components/AudioDevices.svelte";
  import Icon from "#lib/components/Icon.svelte";
  import MicrophoneTest from "#lib/components/MicrophoneTest.svelte";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { playTestSound } from "#lib/sounds.ts";
  import { saveSettings, settings } from "#lib/settings.svelte.ts";
  import { MUTE_SHORTCUT } from "#lib/shortcuts.ts";
  import { voice } from "#lib/voice.svelte.ts";

  let soundError = $state<string | null>(null);

  async function testSound() {
    soundError = null;
    try {
      await playTestSound();
    } catch {
      soundError = "The test sound couldn't be played.";
    }
  }
</script>

<SettingsHeader title="Voice" description="Used in calls. Changes apply at once, also during a call." />

<AudioDevices>
  {#snippet microphoneExtra()}
    <MicrophoneTest />
    <label class="option plain">
      <input
        type="checkbox"
        checked={settings.noiseSuppression}
        onchange={(e) => voice.setNoiseSuppression(e.currentTarget.checked)}
      />
      <span class="option-text">
        Reduce background noise
        <span class="hint">Filters out keyboards, fans and other steady sounds.</span>
      </span>
    </label>
  {/snippet}
  {#snippet speakerAction()}
    <button class="play" onclick={testSound}><Icon name="speaker" /> Play test sound</button>
  {/snippet}
</AudioDevices>
{#if soundError}<p class="hint error" role="alert">{soundError}</p>{/if}

<section>
  <label class="label" for="soundboard-volume">Soundboard volume</label>
  <div class="row">
    <input
      id="soundboard-volume"
      type="range"
      min="0"
      max="1"
      step="0.05"
      value={settings.soundboardVolume}
      onchange={(e) => saveSettings({ soundboardVolume: e.currentTarget.valueAsNumber })}
    />
    <span class="volume">{Math.round(settings.soundboardVolume * 100)}%</span>
  </div>
  <p class="hint">How loud sounds that people in a call play from the soundboard are for you.</p>
</section>

<section>
  <h2 class="label">Shortcut</h2>
  <div class="shortcut">
    <span>Mute or unmute yourself in a call</span>
    <kbd>{MUTE_SHORTCUT}</kbd>
  </div>
</section>

<style>
  .plain {
    padding: 0;
  }

  .plain:hover {
    background: none;
  }

  .play {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
  }

  h2 {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  .volume {
    width: 48px;
    color: var(--text-2);
    text-align: right;
  }

  .shortcut {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-8) var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .shortcut span {
    flex: 1;
  }

  kbd {
    padding: 0 var(--space-8);
    border: 1px solid var(--line-strong);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    font-family: inherit;
    font-size: var(--font-size-sm);
    line-height: var(--line-height-md);
  }
</style>
