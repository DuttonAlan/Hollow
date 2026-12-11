<script lang="ts">
  import { availabilityLabel } from "#lib/status.ts";
  import type { Availability } from "#lib/types.ts";

  // Whether someone is online, away or not to be disturbed. Each has its own shape as well as its color.
  let { status, size = 8, label = true }: { status: Availability; size?: number; label?: boolean } = $props();
</script>

<span
  class="dot {status}"
  style:width="{size}px"
  style:height="{size}px"
  role={label ? "img" : undefined}
  aria-label={label ? availabilityLabel(status) : undefined}
  aria-hidden={label ? undefined : "true"}
  title={label ? availabilityLabel(status) : undefined}
></span>

<style>
  .dot {
    display: inline-block;
    flex-shrink: 0;
    border-radius: 50%;
  }

  .online {
    background: var(--ok);
  }

  /* A crescent. */
  .away {
    background: var(--warn);
    mask: radial-gradient(circle at 20% 20%, transparent 32%, black 33%);
  }

  /* A bar across the middle. */
  .doNotDisturb {
    background: var(--bad);
    mask:
      linear-gradient(black, black) center / 100% 100% no-repeat,
      linear-gradient(black, black) center / 60% 25% no-repeat;
    mask-composite: exclude;
  }
</style>
