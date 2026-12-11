<script lang="ts">
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Avatar from "./Avatar.svelte";
  import CallDuration from "./CallDuration.svelte";

  // The running call of a conversation, to join it or to open it when already in it.
  let { conversationId }: { conversationId: string } = $props();

  const MAX_AVATARS = 4;
  const MAX_NAMES = 3;
  const list = new Intl.ListFormat("en-GB", { type: "conjunction" });

  const call = $derived(calls.get(conversationId));
  const joined = $derived(voice.conversationId === conversationId);

  const names = $derived.by(() => {
    const ids = call?.participantIds ?? [];
    const others = ids.filter((id) => id !== session.user?.id).map((id) => chat.users[id]?.displayName ?? "Someone");
    const self = others.length < ids.length ? ["you"] : [];
    if (others.length + self.length <= MAX_NAMES + 1) return list.format([...others, ...self]);
    const hidden = others.length - MAX_NAMES;
    return list.format([...others.slice(0, MAX_NAMES), ...self, `${hidden} ${hidden === 1 ? "other" : "others"}`]);
  });
</script>

{#if call || joined}
  <section aria-label="Voice call">
    {#if call}
      <span class="avatars">
        {#each call.participantIds.slice(0, MAX_AVATARS) as id (id)}
          <span class="avatar"><Avatar {id} name={chat.users[id]?.displayName ?? "?"} size={24} /></span>
        {/each}
      </span>
    {/if}
    <p>
      <strong>Voice call</strong>
      {#if call}with {names} · <CallDuration startedAt={call.startedAt} />{/if}
    </p>
    {#if joined}
      <button class="primary" onclick={() => (voice.expanded = true)}>Open call</button>
    {:else}
      <button class="primary" onclick={() => voice.join(conversationId)}>Join</button>
    {/if}
  </section>
{/if}

<style>
  section {
    display: flex;
    align-items: center;
    flex-shrink: 0;
    gap: var(--space-16);
    margin: var(--space-16) var(--space-24) 0;
    padding: var(--space-8) var(--space-8) var(--space-8) var(--space-16);
    border-radius: var(--radius);
    background: var(--accent-soft);
  }

  .avatars {
    display: flex;
  }

  .avatar {
    display: flex;
    border: 2px solid var(--accent-soft);
    border-radius: 50%;
  }

  .avatar + .avatar {
    margin-left: calc(-1 * var(--space-8));
  }

  p {
    flex: 1;
    min-width: 0;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  strong {
    color: var(--text);
    font-weight: 600;
  }

  button {
    flex-shrink: 0;
  }
</style>
