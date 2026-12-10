<script lang="ts">
  import { downloads } from "#lib/downloads.svelte.ts";
  import { formatBytes } from "#lib/format.ts";
  import type { Attachment } from "#lib/types.ts";
  import Icon from "./Icon.svelte";

  let { file }: { file: Attachment } = $props();

  const download = $derived(downloads.states[file.id]);
</script>

<div class="card">
  <Icon name="file" />
  <div class="text">
    <span class="name" title={file.fileName}>{file.fileName}</span>
    <span class="detail" class:failed={download === "failed"} role="status">
      {#if download === "saving"}Saving…
      {:else if download === "saved"}Saved to Downloads
      {:else if download === "failed"}Couldn't save the file
      {:else}{formatBytes(file.sizeBytes)}{/if}
    </span>
  </div>
  <button
    onclick={() => downloads.save(file.id)}
    disabled={download === "saving"}
    aria-label="Download {file.fileName}"
    title="Download"><Icon name="download" /></button
  >
</div>

<style>
  .card {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    width: 320px;
    max-width: 100%;
    padding: var(--space-8) var(--space-8) var(--space-8) var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    color: var(--text-2);
  }

  .text {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
  }

  .name {
    overflow: hidden;
    color: var(--text);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .detail {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .failed {
    color: var(--bad);
  }

  button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: var(--control);
    padding: 0;
    border-color: transparent;
    background: none;
    color: var(--accent);
  }

  button:hover:not(:disabled) {
    background: var(--hover);
  }
</style>
