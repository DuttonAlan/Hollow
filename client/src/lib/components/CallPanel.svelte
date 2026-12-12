<script lang="ts">
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { profileCard } from "#lib/profileCard.svelte.ts";
  import { screens } from "#lib/screens.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { soundboard } from "#lib/soundboard.svelte.ts";
  import { voice, type VoiceParticipant } from "#lib/voice.svelte.ts";
  import AudioDevices from "./AudioDevices.svelte";
  import Avatar from "./Avatar.svelte";
  import CallDuration from "./CallDuration.svelte";
  import Dialog from "./Dialog.svelte";
  import Icon from "./Icon.svelte";
  import LeaveCallButton from "./LeaveCallButton.svelte";
  import MuteButton from "./MuteButton.svelte";
  import ScreenStage from "./ScreenStage.svelte";
  import ShareButton from "./ShareButton.svelte";
  import SoundboardPicker from "./SoundboardPicker.svelte";

  // The call this client is in: who is there, who speaks or is muted, and the controls.
  let choosingDevices = $state(false);
  /** Where the soundboard button is, while the soundboard is open. */
  let soundboardAnchor = $state<DOMRect | null>(null);

  const call = $derived(voice.conversationId ? calls.get(voice.conversationId) : undefined);
  const status = $derived(
    {
      idle: "",
      connecting: "Connecting…",
      connected: voice.participants.length > 1 ? "" : "Waiting for others to join",
      reconnecting: "Connection lost. Reconnecting…",
    }[voice.status],
  );

  function nameOf({ userId }: VoiceParticipant): string {
    return userId === session.user?.id ? "You" : displayName(userId);
  }

  function displayName(userId: string): string {
    return chat.users[userId]?.displayName ?? "Someone";
  }
</script>

<section class:watching={screens.watchingId} aria-label="Voice call">
  <header>
    <p>
      <strong>Voice call</strong>
      {#if call}· <CallDuration startedAt={call.startedAt} />{/if}
    </p>
    {#if screens.sharerIds.length}
      <div class="screens" role="group" aria-label="Shared screens">
        {#each screens.sharerIds as id (id)}
          {@const watched = screens.watchingId === id}
          {@const label = watched ? `Stop watching ${displayName(id)}'s screen` : `Watch ${displayName(id)}'s screen`}
          <button
            class="screen"
            class:watched
            onclick={() => screens.watch(watched ? null : id)}
            aria-pressed={watched}
            aria-label={label}
            title={label}
          >
            <Icon name="screen" size={16} />
            <span class="name">{displayName(id)}</span>
          </button>
        {/each}
      </div>
    {/if}
    <button class="icon" onclick={() => (voice.expanded = false)} aria-label="Hide call" title="Hide call">
      <Icon name="collapse" />
    </button>
  </header>

  {#if screens.watchingId}<ScreenStage name={displayName(screens.watchingId)} />{/if}

  <ul>
    {#each voice.participants as participant (participant.userId)}
      <li>
        <button
          class="avatar"
          class:speaking={participant.speaking}
          onclick={(e) => profileCard.open(participant.userId, e)}
          aria-label="Profile of {nameOf(participant)}"
        >
          <Avatar id={participant.userId} name={chat.users[participant.userId]?.displayName ?? "?"} size={screens.watchingId ? 40 : 64} />
          {#if participant.muted}<span class="muted" role="img" aria-label="Muted"><Icon name="micOff" size={16} /></span>{/if}
        </button>
        <span class="name">{nameOf(participant)}</span>
      </li>
    {/each}
  </ul>

  <p role="status">{status}</p>
  {#if screens.sharing}<p role="status">You're sharing your screen.</p>{/if}
  {#if soundboard.lastPlayed}
    {@const { userId, sound } = soundboard.lastPlayed}
    <p role="status">
      {userId === session.user?.id ? "You" : displayName(userId)} played {sound.emoji ? `${sound.emoji} ` : ""}{sound.name}
    </p>
  {/if}
  {#if screens.error}<p class="error" role="alert">{screens.error}</p>{/if}
  {#if voice.deviceError}<p class="error" role="alert">{voice.deviceError}</p>{/if}

  <div class="controls">
    <MuteButton />
    <ShareButton />
    <button
      class="soundboard"
      onclick={(e) => (soundboardAnchor = e.currentTarget.getBoundingClientRect())}
      aria-label="Soundboard"
      title="Soundboard"
      aria-haspopup="dialog"
    >
      <Icon name="music" />
    </button>
    <button
      class="devices"
      onclick={() => (choosingDevices = true)}
      aria-label="Microphone and speakers"
      title="Microphone and speakers"
    >
      <Icon name="settings" />
    </button>
    <LeaveCallButton />
  </div>
</section>

{#if soundboardAnchor}
  <SoundboardPicker anchor={soundboardAnchor} onclose={() => (soundboardAnchor = null)} />
{/if}

<Dialog bind:open={choosingDevices} title="Microphone and speakers">
  <AudioDevices />
</Dialog>

<style>
  section {
    display: flex;
    flex-direction: column;
    align-items: center;
    flex-shrink: 0;
    gap: var(--space-16);
    /* Leaves room for messages in small windows. */
    max-height: 50vh;
    margin: var(--space-16) var(--space-24) 0;
    padding: var(--space-8) var(--space-8) var(--space-16) var(--space-16);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  .watching {
    max-height: 64vh;
  }

  /* The screen gives way, not the names. */
  .watching ul {
    flex-shrink: 0;
    max-height: 80px;
  }

  @media (max-height: 640px) {
    .watching ul {
      display: none;
    }
  }

  .screens {
    display: flex;
    flex: 1;
    flex-wrap: wrap;
    justify-content: center;
    gap: var(--space-8);
    min-width: 0;
  }

  .screen {
    display: inline-flex;
    align-items: center;
    gap: var(--space-8);
    max-width: 200px;
    background: none;
  }

  .screen:hover {
    background: var(--hover);
  }

  .watched {
    border-color: var(--accent);
    background: var(--accent-soft);
    color: var(--accent);
  }

  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    align-self: stretch;
    flex-shrink: 0;
    gap: var(--space-16);
  }

  p {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  p:empty {
    display: none;
  }

  strong {
    color: var(--text);
    font-weight: 600;
  }

  ul {
    display: flex;
    flex-wrap: wrap;
    justify-content: center;
    gap: var(--space-16);
    min-height: 0;
    margin: 0;
    /* Room for the ring around speakers. */
    padding: var(--space-4);
    overflow-y: auto;
    list-style: none;
  }

  li {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: var(--space-8);
    width: 96px;
  }

  .avatar {
    position: relative;
    display: flex;
    height: auto;
    padding: 0;
    border: none;
    background: none;
    border-radius: 50%;
    transition: box-shadow 120ms;
  }

  .speaking {
    box-shadow:
      0 0 0 2px var(--surface-2),
      0 0 0 4px var(--ok);
  }

  .muted {
    position: absolute;
    right: calc(-1 * var(--space-4));
    bottom: calc(-1 * var(--space-4));
    display: flex;
    padding: var(--space-4);
    border-radius: 50%;
    background: var(--surface);
    color: var(--bad);
  }

  .name {
    max-width: 100%;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .controls {
    display: flex;
    flex-shrink: 0;
    gap: var(--space-8);
  }

  .soundboard,
  .devices,
  .icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    padding: 0;
    background: none;
  }

  .soundboard,
  .devices {
    flex: 1;
    min-width: var(--space-64);
  }

  .icon {
    width: var(--control);
    border-color: transparent;
    color: var(--text-2);
  }

  .soundboard:hover,
  .devices:hover,
  .icon:hover {
    background: var(--hover);
  }

  .error {
    color: var(--bad);
  }
</style>
