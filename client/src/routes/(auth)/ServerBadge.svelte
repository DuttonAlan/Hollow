<script lang="ts">
  import { settings } from "#lib/settings.svelte.ts";
</script>

<div class="server">
  <span>Server <strong>{settings.serverUrl.replace(/^https?:\/\//, "")}</strong></span>
  <a href="/server">Change</a>
</div>
