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

  // Icon paths are 24×24 strokes.
  const links = [
    {
      href: "/",
      label: "Conversations",
      icon: ["M4 5h16v11H9l-5 4z"],
    },
    {
      href: "/dev/call",
      label: "Test call",
      icon: ["M5 4h4l2 5-3 2a11 11 0 0 0 5 5l2-3 5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2"],
    },
    {
      href: "/settings",
      label: "Settings",
      icon: ["M4 7h10M18 7h2M4 17h4M12 17h8", "M16 5v4M10 15v4"],
    },
  ];
</script>

<aside>
  <header>Hollow</header>

  <nav>
    {#each links as link (link.href)}
      <a href={link.href} class:active={page.url.pathname === link.href}>
        <svg viewBox="0 0 24 24" aria-hidden="true">
          {#each link.icon as d (d)}<path {d} />{/each}
        </svg>
        {link.label}
      </a>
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
    width: var(--sidebar-width);
    flex-shrink: 0;
    background: var(--bg);
    border-right: 1px solid var(--line);
  }

  header {
    display: flex;
    align-items: center;
    height: 64px;
    padding: 0 var(--space-16);
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    font-weight: 600;
    letter-spacing: -0.01em;
  }

  nav {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: 0 var(--space-8);
    flex: 1;
  }

  nav a {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: var(--control);
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    color: var(--text-2);
    text-decoration: none;
  }

  nav a:hover {
    background: var(--hover);
    color: var(--text);
  }

  nav a.active {
    background: var(--surface-2);
    color: var(--text);
    font-weight: 600;
  }

  svg {
    width: 20px;
    height: 20px;
    flex-shrink: 0;
    fill: none;
    stroke: currentColor;
    stroke-width: 2;
    stroke-linecap: round;
    stroke-linejoin: round;
  }

  nav a.active svg {
    stroke: var(--accent);
  }

  footer {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: 64px;
    padding: 0 var(--space-16);
    border-top: 1px solid var(--line);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .dot {
    width: 8px;
    height: 8px;
    border-radius: 50%;
    flex-shrink: 0;
    background: var(--text-2);
  }
  .dot.connected {
    background: var(--ok);
  }
  .dot.connecting {
    background: var(--warn);
  }
  .dot.error {
    background: var(--bad);
  }
</style>
