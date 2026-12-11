<script lang="ts">
  import { untrack } from "svelte";
  import { MicrophoneTest } from "#lib/microphoneTest.ts";
  import { settings } from "#lib/settings.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Icon from "./Icon.svelte";

  // Checks the microphone chosen for calls before joining one. Releases it when stopped, when this leaves the page,
  // and when a call starts.
  const SEGMENTS = 24;

  let test = $state<MicrophoneTest | null>(null);
  let level = $state(0);
  let hearSelf = $state(false);
  let error = $state<string | null>(null);

  const inCall = $derived(voice.status !== "idle");
  const lit = $derived(Math.round(level * SEGMENTS));

  async function start() {
    stop();
    error = null;
    const current = new MicrophoneTest();
    test = current;
    try {
      await current.start((l) => (level = l), hearSelf);
    } catch (e) {
      if (test !== current) return;
      stop();
      error =
        e instanceof DOMException && e.name === "NotAllowedError"
          ? "Hollow isn't allowed to use your microphone. Allow it in your system's privacy settings."
          : "Your microphone can't be used.";
    }
  }

  function stop() {
    test?.stop();
    test = null;
    level = 0;
  }

  function toggleHearSelf(on: boolean) {
    hearSelf = on;
    void test?.setHearSelf(on);
  }

  // Leaving the page.
  $effect(() => stop);

  // A call needs the microphone.
  $effect(() => {
    if (inCall) untrack(stop);
  });

  // Another microphone, or other filtering, while testing.
  $effect(() => {
    void settings.microphone;
    void settings.noiseSuppression;
    untrack(() => {
      if (test) void start();
    });
  });
</script>

<div class="test">
  <div class="meter-row">
    {#if test}
      <button class="toggle" onclick={stop}><Icon name="mic" /> Stop test</button>
    {:else}
      <button class="toggle primary" onclick={start} disabled={inCall}><Icon name="mic" /> Test microphone</button>
    {/if}
    <span
      class="meter"
      role="meter"
      aria-label="Microphone level"
      aria-valuemin="0"
      aria-valuemax="100"
      aria-valuenow={Math.round(level * 100)}
    >
      {#each { length: SEGMENTS }, i (i)}
        <span class="segment" class:lit={i < lit}></span>
      {/each}
    </span>
  </div>
  <p class="hint" class:error role={error ? "alert" : undefined}>
    {#if error}
      {error}
    {:else if inCall}
      You're in a call. Your microphone can be tested when you're not.
    {:else if test}
      Say something: the bar should move while you speak.
    {:else}
      Check that your friends will hear you before you join a call.
    {/if}
  </p>
  <label class="check">
    <input type="checkbox" checked={hearSelf} onchange={(e) => toggleHearSelf(e.currentTarget.checked)} />
    <span class="text">
      Hear yourself
      <span class="hint">Plays your microphone back while testing. Use headphones.</span>
    </span>
  </label>
</div>

<style>
  .test {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
    padding: var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .meter-row {
    display: flex;
    align-items: center;
    gap: var(--space-16);
  }

  .toggle {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
  }

  .meter {
    display: flex;
    flex: 1;
    gap: var(--space-4);
    min-width: 0;
  }

  .segment {
    flex: 1;
    height: 16px;
    border-radius: 4px;
    background: var(--line-strong);
  }

  .segment.lit {
    background: var(--accent);
  }

  .hint {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .hint.error {
    color: var(--bad);
  }

  .check {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    cursor: pointer;
  }

  .check input {
    margin: 0;
  }

  .text {
    display: flex;
    flex-direction: column;
  }
</style>
