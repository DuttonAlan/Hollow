<script lang="ts">
  import { page } from "$app/state";
  import { getVersion } from "@tauri-apps/api/app";
  import { isTauri } from "@tauri-apps/api/core";
  import Icon, { type IconName } from "#lib/components/Icon.svelte";
  import { session } from "#lib/session.svelte.ts";

  let { children } = $props();

  interface Section {
    href: string;
    label: string;
    icon: IconName;
  }

  const groups = $derived<{ title: string; sections: Section[] }[]>([
    {
      title: "You",
      sections: [
        { href: "/settings/profile", label: "Profile", icon: "person" },
        { href: "/settings/appearance", label: "Appearance", icon: "appearance" },
        { href: "/settings/notifications", label: "Notifications", icon: "bell" },
        { href: "/settings/voice", label: "Voice", icon: "mic" },
        { href: "/settings/app", label: "App", icon: "power" },
      ],
    },
    {
      title: "Server",
      sections: [
        ...(session.user?.isAdmin ? [{ href: "/settings/invites", label: "Invites", icon: "invite" } as const] : []),
        { href: "/settings/emoji", label: "Emoji", icon: "emoji" },
        { href: "/settings/soundboard", label: "Soundboard", icon: "music" },
        { href: "/settings/connection", label: "Connection", icon: "server" },
      ],
    },
  ]);

  let version = $state<string | null>(null);
  $effect(() => {
    if (isTauri()) getVersion().then((v) => (version = v), () => {});
  });
</script>

<div class="settings">
  <div class="sections">
    <h1>Settings</h1>
    <nav aria-label="Settings">
      {#each groups as group (group.title)}
        <h2>{group.title}</h2>
        {#each group.sections as section (section.href)}
          {@const current = page.url.pathname === section.href}
          <a href={section.href} aria-current={current ? "page" : undefined}>
            <Icon name={section.icon} />
            {section.label}
          </a>
        {/each}
      {/each}
    </nav>
    <span class="spacer"></span>
    <button class="signout" onclick={() => session.logout()}><Icon name="leave" /> Sign out</button>
    <span class="version">Hollow{version ? ` ${version}` : ""}</span>
  </div>

  <div class="content">
    <div class="column">
      {@render children()}
    </div>
  </div>
</div>

<style>
  .settings {
    display: flex;
    flex: 1;
    min-height: 0;
  }

  .sections {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    flex-shrink: 0;
    width: 224px;
    padding: var(--space-16) var(--space-8);
    border-right: 1px solid var(--line);
    overflow-y: auto;
  }

  h1 {
    padding: 0 var(--space-8) var(--space-8);
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
  }

  nav {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  h2 {
    padding: var(--space-8) var(--space-8) var(--space-4);
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    font-weight: 400;
    letter-spacing: normal;
  }

  h2:not(:first-child) {
    padding-top: var(--space-16);
  }

  nav a,
  .signout {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    height: var(--control);
    padding: 0 var(--space-8);
    border: none;
    border-radius: var(--radius-sm);
    background: none;
    color: var(--text-2);
    text-decoration: none;
    text-align: left;
  }

  nav a:hover,
  .signout:hover {
    background: var(--hover);
    color: var(--text);
  }

  nav a[aria-current] {
    background: var(--surface-2);
    color: var(--text);
    font-weight: 500;
  }

  nav a[aria-current] :global(svg) {
    color: var(--accent);
  }

  .spacer {
    flex: 1;
  }

  .version {
    padding: var(--space-8) var(--space-8) 0;
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .content {
    flex: 1;
    min-width: 0;
    overflow-y: auto;
    padding: var(--space-24) var(--space-32) var(--space-40);
  }

  .column {
    display: flex;
    flex-direction: column;
    gap: var(--space-32);
    max-width: 608px;
  }

  /* Shared by the sections. */

  .content :global(section) {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  .content :global(.label) {
    font-weight: 500;
  }

  .content :global(.hint) {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .content :global(.ok) {
    color: var(--ok);
  }

  .content :global(.error) {
    color: var(--bad);
  }

  .content :global(.row) {
    display: flex;
    align-items: center;
    gap: var(--space-8);
  }

  .content :global(.row input) {
    flex: 1;
    min-width: 0;
  }

  /* A bordered list of choices, one per row. */
  .content :global(.options) {
    display: flex;
    flex-direction: column;
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .content :global(.option) {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-8) var(--space-16);
    cursor: pointer;
  }

  .content :global(.option + .option) {
    border-top: 1px solid var(--line);
  }

  .content :global(.option:hover) {
    background: var(--hover);
  }

  .content :global(.option:first-child) {
    border-radius: var(--radius) var(--radius) 0 0;
  }

  .content :global(.option:last-child) {
    border-radius: 0 0 var(--radius) var(--radius);
  }

  .content :global(.option:only-child) {
    border-radius: var(--radius);
  }

  .content :global(.option input) {
    flex-shrink: 0;
    margin: 0;
  }

  .content :global(.option-text) {
    display: flex;
    flex-direction: column;
  }

  .content :global(select) {
    width: 100%;
    height: var(--control);
    padding: 0 var(--space-8);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    text-overflow: ellipsis;
  }
</style>
