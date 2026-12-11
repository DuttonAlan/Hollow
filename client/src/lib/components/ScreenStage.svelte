<script lang="ts">
  import type { RemoteVideoTrack } from "livekit-client";
  import type { Attachment } from "svelte/attachments";
  import { screens } from "#lib/screens.svelte.ts";
  import Icon from "./Icon.svelte";

  // The shared screen being watched, with fullscreen and pop-out.
  let { name }: { name: string } = $props();

  let stage = $state<HTMLDivElement>();
  let fullscreen = $state(false);

  function play(track: RemoteVideoTrack): Attachment<HTMLVideoElement> {
    return (video) => {
      track.attach(video);
      return () => void track.detach(video);
    };
  }

  async function toggleFullscreen() {
    try {
      if (fullscreen) await document.exitFullscreen();
      else await stage?.requestFullscreen();
    } catch (e) {
      console.warn("[screens] could not change fullscreen", e);
    }
  }
</script>

<svelte:document onfullscreenchange={() => (fullscreen = !!stage && document.fullscreenElement === stage)} />

<div class="stage" class:fullscreen bind:this={stage}>
  {#if screens.poppedOut}
    <p>{name}'s screen is open in its own window.</p>
    <button onclick={() => screens.closePopout()}>Show it here</button>
  {:else if screens.track}
    <!-- The button does the same for keyboards. The sound comes from the call. -->
    <!-- svelte-ignore a11y_media_has_caption -->
    <video {@attach play(screens.track)} ondblclick={toggleFullscreen} aria-label="{name}'s screen"></video>
    <div class="actions">
      {#if document.pictureInPictureEnabled && !fullscreen}
        <button class="icon" onclick={() => screens.popOut()} aria-label="Open in its own window" title="Open in its own window">
          <Icon name="popOut" />
        </button>
      {/if}
      {#if document.fullscreenEnabled}
        {@const label = fullscreen ? "Exit fullscreen" : "Fullscreen"}
        <button class="icon" onclick={toggleFullscreen} aria-label={label} title={label}>
          <Icon name={fullscreen ? "exitFullscreen" : "fullscreen"} />
        </button>
      {/if}
    </div>
  {:else}
    <p role="status">Loading {name}'s screen…</p>
  {/if}
</div>

<style>
  .stage {
    position: relative;
    display: flex;
    flex: 0 1 auto;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: var(--space-16);
    width: 100%;
    min-height: 120px;
    aspect-ratio: 16 / 9;
    overflow: hidden;
    border-radius: var(--radius-sm);
    background: var(--bg);
  }

  .fullscreen {
    border-radius: 0;
  }

  video {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: contain;
  }

  p {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .actions {
    position: absolute;
    right: var(--space-8);
    bottom: var(--space-8);
    display: flex;
    gap: var(--space-8);
    opacity: 0;
    transition: opacity 120ms;
  }

  .stage:hover .actions,
  .actions:focus-within {
    opacity: 1;
  }

  .icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: var(--control);
    padding: 0;
  }
</style>
