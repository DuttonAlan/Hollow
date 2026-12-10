<script lang="ts">
  import { errorMessage } from "#lib/api.ts";
  import Dialog from "./Dialog.svelte";

  interface Props {
    open?: boolean;
    title: string;
    text: string;
    action: string;
    /** Closes the dialog when done; an error is shown in it instead. */
    onconfirm: () => Promise<void>;
  }

  let { open = $bindable(false), title, text, action, onconfirm }: Props = $props();

  let busy = $state(false);
  let error = $state<string | null>(null);

  $effect(() => {
    if (open) error = null;
  });

  async function confirm() {
    busy = true;
    error = null;
    try {
      await onconfirm();
      open = false;
    } catch (e) {
      error = errorMessage(e);
    } finally {
      busy = false;
    }
  }
</script>

<Dialog bind:open {title}>
  <p class="text">{text}</p>
  {#if error}<p class="error" role="alert">{error}</p>{/if}
  <div class="actions">
    <button onclick={() => (open = false)}>Cancel</button>
    <!-- svelte-ignore a11y_autofocus -->
    <button class="primary" disabled={busy} onclick={confirm} autofocus>{action}</button>
  </div>
</Dialog>

<style>
  .text {
    color: var(--text-2);
    overflow-wrap: anywhere;
  }

  .error {
    margin-top: var(--space-8);
    color: var(--bad);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .actions {
    display: flex;
    justify-content: flex-end;
    gap: var(--space-8);
    margin-top: var(--space-24);
  }
</style>
