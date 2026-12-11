<script lang="ts">
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { voice, type VoiceParticipant } from "#lib/voice.svelte.ts";
  import AudioDevices from "./AudioDevices.svelte";
  import Avatar from "./Avatar.svelte";
  import CallDuration from "./CallDuration.svelte";
  import Dialog from "./Dialog.svelte";
  import Icon from "./Icon.svelte";
  import LeaveCallButton from "./LeaveCallButton.svelte";
  import MuteButton from "./MuteButton.svelte";

  // The call this client is in: who is there, who speaks or is muted, and the controls.
  let choosingDevices = $state(false);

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
    return userId === session.user?.id ? "You" : (chat.users[userId]?.displayName ?? "Someone");
  }
</script>

<section aria-label="Voice call">
  <header>
    <p>
      <strong>Voice call</strong>
      {#if call}· <CallDuration startedAt={call.startedAt} />{/if}
    </p>
    <button class="icon" onclick={() => (voice.expanded = false)} aria-label="Hide call" title="Hide call">
      <Icon name="collapse" />
    </button>
  </header>

  <ul>
    {#each voice.participants as participant (participant.userId)}
      <li>
        <span class="avatar" class:speaking={participant.speaking}>
          <Avatar id={participant.userId} name={chat.users[participant.userId]?.displayName ?? "?"} size={64} />
          {#if participant.muted}<span class="muted" role="img" aria-label="Muted"><Icon name="micOff" size={16} /></span>{/if}
        </span>
        <span class="name">{nameOf(participant)}</span>
      </li>
    {/each}
  </ul>

  <p role="status">{status}</p>
  {#if voice.deviceError}<p class="error" role="alert">{voice.deviceError}</p>{/if}

  <div class="controls">
    <MuteButton />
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

  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    align-self: stretch;
    flex-shrink: 0;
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

  .devices,
  .icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    padding: 0;
    background: none;
  }

  .devices {
    flex: 1;
    min-width: var(--space-64);
  }

  .icon {
    width: var(--control);
    border-color: transparent;
    color: var(--text-2);
  }

  .devices:hover,
  .icon:hover {
    background: var(--hover);
  }

  .error {
    color: var(--bad);
  }
</style>
