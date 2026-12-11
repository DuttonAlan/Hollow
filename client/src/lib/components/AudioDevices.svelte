<script lang="ts">
  import { canChooseSpeaker, listAudioDevices, type AudioDeviceKind } from "#lib/audioDevices.ts";
  import type { Snippet } from "svelte";
  import { settings, type AudioDevice } from "#lib/settings.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";

  // Choice of microphone and speakers for calls. Applies at once, also to a running call.
  interface Props {
    /** Shown under the microphone. */
    microphoneExtra?: Snippet;
    /** Shown next to the speakers, where they can be chosen. */
    speakerAction?: Snippet;
  }

  let { microphoneExtra, speakerAction }: Props = $props();
  const uid = $props.id();

  let microphones = $state<AudioDevice[]>([]);
  let speakers = $state<AudioDevice[]>([]);
  let loaded = $state(false);
  let error = $state<string | null>(null);

  async function load(ask = false) {
    error = null;
    try {
      microphones = await listAudioDevices("audioinput", ask);
      if (canChooseSpeaker) speakers = await listAudioDevices("audiooutput");
      if (ask && microphones.length === 0) error = "No microphone found.";
    } catch {
      if (ask) error = "Hollow isn't allowed to use your microphone. Allow it in your system's privacy settings.";
    }
    loaded = true;
  }

  $effect(() => {
    void load();
    const reload = () => void load();
    navigator.mediaDevices?.addEventListener("devicechange", reload);
    return () => navigator.mediaDevices?.removeEventListener("devicechange", reload);
  });

  /** As the list names it now: by ID, or by label if the ID changed. */
  function current(devices: AudioDevice[], saved: AudioDevice | null): AudioDevice | undefined {
    return saved ? (devices.find((d) => d.id === saved.id) ?? devices.find((d) => d.label === saved.label)) : undefined;
  }

  function choose(kind: AudioDeviceKind, devices: AudioDevice[], id: string) {
    void voice.chooseDevice(kind, devices.find((d) => d.id === id) ?? null);
  }
</script>

{#snippet picker(
  kind: AudioDeviceKind,
  label: string,
  devices: AudioDevice[],
  saved: AudioDevice | null,
  action?: Snippet,
)}
  {@const selected = current(devices, saved)}
  <div class="field">
    <label for="{uid}-{kind}">{label}</label>
    <div class="choice">
      <select
        id="{uid}-{kind}"
        value={selected?.id ?? (saved ? "missing" : "")}
        onchange={(e) => choose(kind, devices, e.currentTarget.value)}
      >
        <option value="">System default</option>
        {#if saved && !selected}
          <option value="missing" disabled>{saved.label}{loaded && devices.length ? " (not connected)" : ""}</option>
        {/if}
        {#each devices as device (device.id)}
          <option value={device.id}>{device.label}</option>
        {/each}
      </select>
      {@render action?.()}
    </div>
  </div>
{/snippet}

<div class="devices">
  {@render picker("audioinput", "Microphone", microphones, settings.microphone)}
  {#if loaded && microphones.length === 0}
    <div class="ask">
      <p>Microphones appear here once Hollow may use them.</p>
      <button onclick={() => load(true)}>Show microphones</button>
    </div>
  {/if}
  {#if error}<p class="error" role="alert">{error}</p>{/if}
  {@render microphoneExtra?.()}

  {#if canChooseSpeaker}
    {@render picker("audiooutput", "Speakers", speakers, settings.speaker, speakerAction)}
  {:else}
    <div class="field">
      <span class="label">Speakers</span>
      <p>Calls play on the output chosen in your system's sound settings.</p>
    </div>
  {/if}
</div>

<style>
  .devices {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
  }

  .field {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  label,
  .label {
    font-weight: 500;
  }

  .choice {
    display: flex;
    gap: var(--space-8);
  }

  select {
    flex: 1;
    min-width: 0;
    height: var(--control);
    padding: 0 var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    text-overflow: ellipsis;
  }

  .ask {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-16);
  }

  .ask button {
    flex-shrink: 0;
  }

  p {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .error {
    color: var(--bad);
  }
</style>
