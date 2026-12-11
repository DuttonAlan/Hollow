<script lang="ts">
  import { untrack } from "svelte";
  import { goto } from "$app/navigation";
  import { calls } from "#lib/calls.svelte.ts";
  import { chat } from "#lib/chat.svelte.ts";
  import { notifications } from "#lib/notifications.ts";
  import { playRingtone } from "#lib/ringtone.ts";
  import { voice } from "#lib/voice.svelte.ts";
  import Avatar from "./Avatar.svelte";

  // Shown over everything while a call rings. With several calls, one after the other.
  const titleId = $props.id();
  let dialog: HTMLDialogElement;
  let heading = $state<HTMLHeadingElement>();

  const conversation = $derived.by(() => {
    const call = calls.ringing.find((c) => c.conversationId !== voice.conversationId && chat.get(c.conversationId));
    return call && chat.get(call.conversationId);
  });
  const conversationId = $derived(conversation?.id);
  const caller = $derived(conversationId ? chat.users[calls.get(conversationId)?.startedBy ?? ""]?.displayName : undefined);
  const text = $derived(
    conversation?.kind === "group" ? `${caller ?? "Someone"} started a voice call` : "Incoming voice call",
  );
  const inCall = $derived(voice.conversationId !== null);

  $effect(() => {
    if (!conversationId) {
      if (dialog.open) dialog.close();
      return;
    }
    if (!dialog.open) dialog.showModal();
    // Not a button: whoever is typing a message must not answer the call with the next space or Enter.
    heading?.focus();
  });

  $effect(() => {
    if (conversationId) untrack(() => notifications.call(conversationId, text));
  });

  // Doesn't ring into a call the user is in.
  $effect(() => {
    if (conversationId && !inCall) return playRingtone();
  });

  function decline() {
    if (conversationId) calls.stopRinging(conversationId);
  }

  function accept() {
    if (!conversationId) return;
    const id = conversationId;
    void voice.join(id);
    void goto(`/c/${id}`);
  }
</script>

<dialog
  bind:this={dialog}
  role="alertdialog"
  aria-labelledby={titleId}
  oncancel={(e) => {
    e.preventDefault();
    decline();
  }}
>
  {#if conversation}
    <Avatar
      id={chat.avatarId(conversation)}
      name={chat.title(conversation)}
      size={64}
      group={conversation.kind === "group"}
    />
    <div class="text">
      <h2 id={titleId} bind:this={heading} tabindex="-1">{chat.title(conversation)}</h2>
      <p>{text}</p>
      {#if inCall}<p>Accepting leaves the call you're in.</p>{/if}
    </div>
    <div class="actions">
      <button onclick={decline}>Decline</button>
      <button class="primary" onclick={accept}>Accept</button>
    </div>
  {/if}
</dialog>

<style>
  dialog {
    width: min(320px, calc(100vw - var(--space-48)));
    padding: var(--space-24);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface);
    color: var(--text);
  }

  dialog[open] {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: var(--space-16);
  }

  dialog::backdrop {
    background: color-mix(in srgb, var(--bg) 70%, transparent);
  }

  .text {
    max-width: 100%;
    text-align: center;
  }

  h2 {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    outline: none;
  }

  p {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  p + p {
    margin-top: var(--space-8);
  }

  .actions {
    display: flex;
    align-self: stretch;
    gap: var(--space-8);
  }

  .actions button {
    flex: 1;
  }
</style>
