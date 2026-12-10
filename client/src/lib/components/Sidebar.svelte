<script lang="ts">
  import { page } from "$app/state";
  import { gateway } from "#lib/gateway.svelte.ts";
  import { settings } from "#lib/settings.svelte.ts";

  const statusLabel = $derived(
    {
      connected: gateway.latencyMs !== null ? `Connected · ${gateway.latencyMs} ms` : "Connected",
      connecting: "Connecting…",
      disconnected: "Disconnected",
      error: "Can't reach server",
    }[gateway.status],
  );

  const links = [
    { href: "/", label: "Conversations" },
    { href: "/dev/call", label: "Test call" },
    { href: "/settings", label: "Settings" },
  ];
</script>

<aside>
  <header>Hollow</header>

  <nav>
    {#each links as link (link.href)}
      <a href={link.href} class:active={page.url.pathname === link.href}>{link.label}</a>
    {/each}
  </nav>

  <footer title={settings.serverUrl}>
    <span class="dot {gateway.status}"></span>
    {statusLabel}
  </footer>
</aside>

<style>
  aside {
    display: flex;
    flex-direction: column;
    width: 240px;
    flex-shrink: 0;
    background: var(--bg-sidebar);
    border-right: 1px solid var(--border);
  }

  header {
    padding: 1rem;
    font-weight: 600;
    font-size: 1.1rem;
  }

  nav {
    display: flex;
    flex-direction: column;
    gap: 2px;
    padding: 0 0.5rem;
    flex: 1;
  }

  nav a {
    padding: 0.45rem 0.6rem;
    border-radius: var(--radius);
    color: var(--text);
    text-decoration: none;
  }

  nav a:hover {
    background: var(--bg-elevated);
  }

  nav a.active {
    background: var(--bg-elevated);
    font-weight: 600;
  }

  footer {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.75rem 1rem;
    border-top: 1px solid var(--border);
    color: var(--text-muted);
    font-size: 0.85rem;
  }

  .dot {
    width: 8px;
    height: 8px;
    border-radius: 50%;
    background: var(--text-muted);
  }
  .dot.connected {
    background: var(--ok);
  }
  .dot.connecting {
    background: var(--warn);
  }
  .dot.error {
    background: var(--err);
  }
</style>
