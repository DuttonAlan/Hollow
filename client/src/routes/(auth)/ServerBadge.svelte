<script lang="ts">
  import { formatServer } from "#lib/format.ts";
  import { settings } from "#lib/settings.svelte.ts";
</script>

<div class="server">
  <span>Server <strong>{formatServer(settings.serverUrl)}</strong></span>
  <a href="/server">Change</a>
</div>
