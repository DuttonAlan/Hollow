<script lang="ts">
  import { initial } from "#lib/format.ts";

  interface Props {
    /** Of the user or group. Picks the color, so it stays the same when the name changes. */
    id: string;
    name: string;
    size?: 24 | 32 | 40 | 64;
    /** Groups get rounded squares, people circles. */
    group?: boolean;
  }

  let { id, name, size = 40, group = false }: Props = $props();

  // As many as there are --avatar-* and --avatar-group-* colors in appearances.css.
  const PERSON_COLORS = 5;
  const GROUP_COLORS = 3;

  const color = $derived.by(() => {
    let hash = 0;
    for (const char of id) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
    return group ? `--avatar-group-${(hash % GROUP_COLORS) + 1}` : `--avatar-${(hash % PERSON_COLORS) + 1}`;
  });
</script>

<span
  class="avatar"
  class:large={size === 40}
  class:huge={size === 64}
  class:group
  style:width="{size}px"
  style:height="{size}px"
  style:background="var({color})"
  aria-hidden="true">{initial(name)}</span
>

<style>
  .avatar {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    border-radius: 50%;
    color: var(--on-avatar);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 600;
    user-select: none;
  }

  .large {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
  }

  .huge {
    font-size: var(--font-size-xl);
    line-height: var(--line-height-xl);
  }

  .group {
    border-radius: var(--radius-sm);
  }
</style>
