<script lang="ts">
  import { formatDuration } from "#lib/format.ts";

  let { startedAt }: { startedAt: string } = $props();

  let now = $state(Date.now());

  $effect(() => {
    const timer = setInterval(() => (now = Date.now()), 1000);
    return () => clearInterval(timer);
  });
</script>

<span>{formatDuration(now - Date.parse(startedAt))}</span>

<style>
  span {
    font-variant-numeric: tabular-nums;
  }
</style>
