<script lang="ts">
  import { initials } from "#lib/format.ts";

  let { name, size = 40 }: { name: string; size?: 32 | 40 } = $props();
</script>

<span class="avatar" class:small={size === 32} aria-hidden="true">{initials(name)}</span>

<style>
  .avatar {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 40px;
    height: 40px;
    border-radius: 50%;
    background: var(--surface-2);
    border: 1px solid var(--line);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 600;
    user-select: none;
  }

  .small {
    width: 32px;
    height: 32px;
  }
</style>
