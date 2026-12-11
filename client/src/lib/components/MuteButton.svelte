<script lang="ts">
  import { MUTE_SHORTCUT } from "#lib/shortcuts.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Icon from "./Icon.svelte";

  const label = $derived(voice.muted ? "Unmute microphone" : "Mute microphone");
</script>

<button class:muted={voice.muted} onclick={() => voice.toggleMute()} aria-label={label} title="{label} ({MUTE_SHORTCUT})">
  <Icon name={voice.muted ? "micOff" : "mic"} />
</button>

<style>
  button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex: 1;
    min-width: var(--space-64);
    padding: 0;
    background: none;
  }

  button:hover {
    background: var(--hover);
  }

  .muted {
    color: var(--bad);
  }
</style>
