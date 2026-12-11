<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import LeaveCallButton from "./LeaveCallButton.svelte";
  import MuteButton from "./MuteButton.svelte";
  import ShareButton from "./ShareButton.svelte";

  // The call this client is in, in the sidebar, so it stays in reach in other conversations.
  const conversation = $derived(voice.conversationId ? chat.get(voice.conversationId) : undefined);
  const count = $derived(voice.participants.length);

  const label = $derived(
    {
      idle: "",
      connecting: "Connecting…",
      connected: voice.latencyMs !== null ? `Voice connected · ${voice.latencyMs} ms` : "Voice connected",
      reconnecting: "Reconnecting…",
    }[voice.status],
  );
</script>

{#if voice.conversationId}
  <section aria-label="Current call">
    <a href="/c/{voice.conversationId}" onclick={() => (voice.expanded = true)}>
      <span class="status" class:pending={voice.status !== "connected"}>{label}</span>
      <span class="where">
        <span class="title">{conversation ? chat.title(conversation) : "Call"}</span>
        {#if count}<span class="count">· {count} {count === 1 ? "person" : "people"}</span>{/if}
      </span>
    </a>
    <div>
      <MuteButton />
      <ShareButton />
      <LeaveCallButton />
    </div>
  </section>
{/if}

<style>
  section {
    display: flex;
    flex-direction: column;
    flex-shrink: 0;
    gap: var(--space-8);
    margin: var(--space-16) var(--space-8) var(--space-8);
    padding: var(--space-16);
    border-radius: var(--radius);
    background: var(--surface-2);
  }

  a {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    text-decoration: none;
  }

  .status {
    color: var(--accent);
    font-weight: 600;
  }

  .pending {
    color: var(--warn);
  }

  .where {
    display: flex;
    gap: var(--space-4);
  }

  .title {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .count {
    flex-shrink: 0;
  }

  div {
    display: flex;
    gap: var(--space-8);
  }
</style>
