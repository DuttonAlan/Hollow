<script lang="ts">
  import { goto } from "$app/navigation";
  import { chat } from "#lib/chat.svelte.ts";
  import { listNames } from "#lib/format.ts";
  import { people } from "#lib/people.svelte.ts";
  import type { Call } from "#lib/types.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Avatar from "./Avatar.svelte";
  import CallDuration from "./CallDuration.svelte";
  import Icon from "./Icon.svelte";

  // A running call on Home: where, how long, who is in it and who shares a screen.
  const MAX_AVATARS = 4;

  let { call }: { call: Call } = $props();

  const conversation = $derived(chat.get(call.conversationId));
  const inCall = $derived(voice.conversationId === call.conversationId);
  const sharing = $derived.by(() => {
    const names = call.screenSharerIds.map((id) => people.name(id));
    if (names.length === 0) return "";
    if (names.length === 1) return names[0] === "You" ? "You're sharing a screen" : `${names[0]} is sharing a screen`;
    return `${listNames(names)} are sharing screens`;
  });

  async function open() {
    if (!inCall) void voice.join(call.conversationId);
    await goto(`/c/${call.conversationId}`);
  }
</script>

{#if conversation}
  <div class="call">
    <Avatar
      id={chat.avatarId(conversation)}
      name={chat.title(conversation)}
      group={conversation.kind === "group"}
    />
    <span class="about">
      <span class="title">{chat.title(conversation)}</span>
      <span class="line">
        <Icon name="speaker" size={16} />
        <span>Voice call · <CallDuration startedAt={call.startedAt} />{sharing ? ` · ${sharing}` : ""}</span>
      </span>
    </span>
    <span class="who">
      <span class="faces">
        {#each call.participantIds.slice(0, MAX_AVATARS) as id (id)}
          <span class="face"><Avatar {id} name={people.get(id)?.displayName ?? "?"} size={32} /></span>
        {/each}
      </span>
      <span class="names">{listNames(call.participantIds.map((id) => people.name(id)))}</span>
    </span>
    <button class="primary join" onclick={open}>
      <Icon name="call" />
      {inCall ? "Open call" : "Join call"}
    </button>
  </div>
{/if}

<style>
  .call {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-16);
    border-radius: var(--radius);
    background: var(--accent-soft);
  }

  .about {
    display: flex;
    flex: 1 1 240px;
    flex-direction: column;
    min-width: 0;
  }

  .title {
    font-weight: 600;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .line {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .line :global(svg) {
    color: var(--accent);
  }

  .who {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    min-width: 0;
  }

  .faces {
    display: flex;
  }

  .face {
    display: flex;
    border-radius: 50%;
    box-shadow: 0 0 0 2px var(--accent-soft);
  }

  .face + .face {
    margin-left: calc(-1 * var(--space-8));
  }

  .names {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .join {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    flex-shrink: 0;
  }
</style>
