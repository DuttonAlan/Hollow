<script lang="ts">
  import "@fontsource-variable/rubik";
  import "../app.css";
  import Sidebar from "#lib/components/Sidebar.svelte";
  import { gateway } from "#lib/gateway.svelte.ts";
  import { gatewayUrl, settings } from "#lib/settings.svelte.ts";

  let { children } = $props();

  // (Re)connect whenever the configured server changes.
  $effect(() => {
    gateway.connect(gatewayUrl(settings.serverUrl));
    return () => gateway.disconnect();
  });
</script>

<div class="app">
  <Sidebar />
  <main>
    {@render children()}
  </main>
</div>

<style>
  .app {
    display: flex;
    height: 100vh;
  }

  main {
    flex: 1;
    min-width: 0;
    overflow: auto;
    padding: var(--space-24);
    background: var(--surface);
  }
</style>
