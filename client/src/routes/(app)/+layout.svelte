<script lang="ts">
  import Sidebar from "#lib/components/Sidebar.svelte";
  import { chat } from "#lib/chat.svelte.ts";
  import { clearThumbnails } from "#lib/media.ts";
  import { uploads } from "#lib/uploads.svelte.ts";
  import { gateway } from "#lib/gateway.svelte.ts";
  import { session } from "#lib/session.svelte.ts";
  import { gatewayUrl, settings } from "#lib/settings.svelte.ts";

  let { children } = $props();

  // Stay connected while signed in; the gateway reconnects by itself.
  $effect(() => {
    gateway.start(gatewayUrl(settings.serverUrl), () => session.accessToken());
    return () => {
      gateway.stop();
      chat.reset();
      uploads.reset();
      clearThumbnails();
    };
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
    display: flex;
    flex-direction: column;
    flex: 1;
    min-width: 0;
    overflow: auto;
    background: var(--surface);
  }
</style>
