<script lang="ts">
  import { formatBytes } from "#lib/format.ts";
  import { uploads } from "#lib/uploads.svelte.ts";
  import Icon from "./Icon.svelte";

  // The files that will be sent with the next message, with their progress.
  let { conversationId }: { conversationId: string } = $props();

  const list = $derived(uploads.list(conversationId));
  const notice = $derived(uploads.notice(conversationId));
</script>

{#if list.length > 0}
  <ul aria-label="Files to send">
    {#each list as upload (upload.id)}
      <li>
        {#if upload.previewUrl}
          <img src={upload.previewUrl} alt="" />
        {:else}
          <span class="icon"><Icon name="file" /></span>
        {/if}
        <div class="text">
          <span class="name" title={upload.file.name}>{upload.file.name}</span>
          {#if upload.status === "failed"}
            <div class="problem">
              <span class="detail failed" title={upload.error}>{upload.error}</span>
              <button type="button" class="link" onclick={() => uploads.retry(upload)}>Retry</button>
            </div>
          {:else if upload.status === "done"}
            <span class="detail">{formatBytes(upload.file.size)}</span>
          {:else}
            <progress value={upload.progress} aria-label="Uploading {upload.file.name}"></progress>
          {/if}
        </div>
        <button
          type="button"
          class="remove"
          onclick={() => uploads.remove(conversationId, upload.id)}
          aria-label="{upload.status === 'done' || upload.status === 'failed' ? 'Remove' : 'Cancel'} {upload.file.name}"
          title={upload.status === "done" || upload.status === "failed" ? "Remove" : "Cancel"}
        >
          <Icon name="close" size={16} />
        </button>
      </li>
    {/each}
  </ul>
{/if}
{#if notice}<p class="failed" role="alert">{notice}</p>{/if}

<style>
  ul {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
    max-height: 184px;
    margin: 0;
    padding: var(--space-4) 0;
    overflow-y: auto;
    list-style: none;
  }

  li {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 240px;
    height: 56px;
    padding: var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface);
  }

  img,
  .icon {
    flex-shrink: 0;
    width: 40px;
    height: 40px;
    border-radius: 4px;
    object-fit: cover;
  }

  .icon {
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--text-2);
  }

  .text {
    display: flex;
    flex: 1;
    flex-direction: column;
    justify-content: center;
    gap: var(--space-4);
    min-width: 0;
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .name,
  .detail {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .detail {
    color: var(--text-2);
  }

  /* After .detail, to win over its color. */
  .failed {
    color: var(--bad);
  }

  .problem {
    display: flex;
    gap: var(--space-8);
  }

  p {
    padding: var(--space-4) var(--space-8);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  progress {
    width: 100%;
    height: 4px;
    margin: 6px 0;
    border: none;
    border-radius: 2px;
    background: var(--line-strong);
    overflow: hidden;
    appearance: none;
  }

  progress::-webkit-progress-bar {
    background: var(--line-strong);
  }

  progress::-webkit-progress-value {
    background: var(--accent);
  }

  .remove {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 24px;
    height: 24px;
    padding: 0;
    border: none;
    background: none;
    color: var(--text-2);
  }

  .remove:hover {
    background: var(--hover);
    color: var(--text);
  }

  .link {
    flex-shrink: 0;
    height: auto;
    padding: 0;
    border: none;
    background: none;
    color: var(--accent);
    font-size: inherit;
    line-height: inherit;
  }
</style>
