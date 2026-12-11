<script lang="ts" module>
  // As many as there are --avatar-* and --avatar-group-* colors in appearances.css.
  export const AVATAR_COLORS = 8;
  const GROUP_COLORS = 3;

  /** The color number of a group, or of a user who isn't known here yet. Users have theirs from the server. */
  export function colorFromId(id: string, group = false): number {
    let hash = 0;
    for (const char of id) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
    return (hash % (group ? GROUP_COLORS : AVATAR_COLORS)) + 1;
  }
</script>

<script lang="ts">
  import { chat } from "#lib/chat.svelte.ts";
  import { initial } from "#lib/format.ts";
  import { loadAvatar, showBlob } from "#lib/media.ts";
  import { people } from "#lib/people.svelte.ts";
  import type { Availability } from "#lib/types.ts";
  import StatusDot from "./StatusDot.svelte";

  interface Props {
    /** Of the user or group. Finds the picture and the color, so they stay the same when the name changes. */
    id: string;
    name: string;
    size?: 24 | 32 | 40 | 64 | 96;
    /** Groups get rounded squares, people circles. */
    group?: boolean;
    /** Adds a dot in the status's color and shape. Nothing is shown for people who are offline. */
    status?: Availability | null;
  }

  let { id, name, size = 40, group = false, status = null }: Props = $props();

  const color = $derived(
    group ? `--avatar-group-${colorFromId(id, true)}` : `--avatar-${people.get(id)?.avatarColor ?? colorFromId(id)}`,
  );

  const avatarId = $derived(group ? chat.get(id)?.avatarId : people.get(id)?.avatarId);
  /** Until the picture is here, or if it can't be loaded, the initial shows. */
  let url = $state<string | null>(null);

  $effect(() => {
    url = null;
    if (!avatarId) return;
    return showBlob(
      loadAvatar(avatarId),
      (u) => (url = u),
      () => (url = null),
    );
  });

  const dotSize = $derived(size >= 64 ? 16 : 8);
</script>

<span class="frame">
  <span
    class="avatar"
    class:large={size === 40}
    class:huge={size >= 64}
    class:group
    class:status={!!status}
    class:big-dot={dotSize === 16}
    style:width="{size}px"
    style:height="{size}px"
    style:background="var({color})"
    aria-hidden="true"
  >
    {#if url}<img src={url} alt="" draggable="false" />{:else}{initial(name)}{/if}
  </span>
  {#if status}<span class="dot"><StatusDot {status} size={dotSize} /></span>{/if}
</span>

<style>
  .frame {
    position: relative;
    display: inline-flex;
    flex-shrink: 0;
  }

  /* Leaves a gap around the dot, whatever is behind the avatar. */
  .status {
    mask: radial-gradient(circle at calc(100% - 3px) calc(100% - 3px), transparent 6px, black 6.5px);
  }

  .status.big-dot {
    mask: radial-gradient(circle at calc(100% - 7px) calc(100% - 7px), transparent 11px, black 11.5px);
  }

  .dot {
    position: absolute;
    right: -1px;
    bottom: -1px;
    display: flex;
  }

  .avatar {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    overflow: hidden;
    border-radius: 50%;
    color: var(--on-avatar);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 600;
    user-select: none;
  }

  img {
    width: 100%;
    height: 100%;
    object-fit: cover;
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
