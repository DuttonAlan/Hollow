<script lang="ts" module>
  import type { Availability } from "#lib/types.ts";
  import type { IconName } from "./Icon.svelte";

  export interface MenuItem {
    label: string;
    /** Shows an icon, or the dot of a status. */
    icon: IconName | { status: Availability };
    action: () => void;
    /** Makes it one of a set of choices, and this one the current one if true. */
    checked?: boolean;
    /** Puts a line above it. */
    separated?: boolean;
  }
</script>

<script lang="ts">
  import { onMount } from "svelte";
  import Icon from "./Icon.svelte";
  import StatusDot from "./StatusDot.svelte";

  // A menu at a point in the window. Closes on a choice, Escape, a click elsewhere, scrolling or resizing.
  let { x, y, items, onclose }: { x: number; y: number; items: MenuItem[]; onclose: () => void } = $props();

  let menu: HTMLDivElement | undefined;
  let left = $state(0);
  let top = $state(0);

  onMount(() => {
    const previous = document.activeElement;
    // Stay inside the window.
    if (!menu) return;
    left = Math.max(8, Math.min(x, window.innerWidth - menu.offsetWidth - 8));
    top = Math.max(8, Math.min(y, window.innerHeight - menu.offsetHeight - 8));
    menu.querySelector("button")?.focus({ preventScroll: true });

    const onscroll = () => onclose();
    window.addEventListener("scroll", onscroll, true);
    return () => {
      window.removeEventListener("scroll", onscroll, true);
      // Give the focus back, unless the choice already moved it.
      const active = document.activeElement;
      if (previous instanceof HTMLElement && (!active || active === document.body || menu?.contains(active))) {
        previous.focus({ preventScroll: true });
      }
    };
  });

  function onkeydown(e: KeyboardEvent) {
    if (!menu) return;
    if (e.key === "Escape" || e.key === "Tab") {
      e.preventDefault();
      onclose();
    } else if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      const buttons = [...menu.querySelectorAll("button")];
      const step = e.key === "ArrowDown" ? 1 : -1;
      const next = buttons.indexOf(document.activeElement as HTMLButtonElement) + step;
      buttons[(next + buttons.length) % buttons.length].focus();
    }
  }
</script>

<svelte:window
  onresize={onclose}
  onblur={onclose}
  onpointerdown={(e) => {
    if (!menu?.contains(e.target as Node)) onclose();
  }}
/>

<div bind:this={menu} class="menu" role="menu" tabindex="-1" style:left="{left}px" style:top="{top}px" {onkeydown}>
  {#each items as item (item.label)}
    {#if item.separated}<hr />{/if}
    <button
      role={item.checked === undefined ? "menuitem" : "menuitemradio"}
      aria-checked={item.checked}
      onclick={() => {
        item.action();
        onclose();
      }}
    >
      {#if typeof item.icon === "string"}
        <Icon name={item.icon} />
      {:else}
        <span class="dot"><StatusDot status={item.icon.status} size={12} label={false} /></span>
      {/if}
      <span class="label">{item.label}</span>
      {#if item.checked}<Icon name="check" size={16} />{/if}
    </button>
  {/each}
</div>

<style>
  .menu {
    position: fixed;
    z-index: 10;
    display: flex;
    flex-direction: column;
    min-width: 160px;
    padding: var(--space-4);
    border: 1px solid var(--line-strong);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
  }

  button {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    padding: 0 var(--space-8);
    border: none;
    background: none;
    font-weight: 400;
  }

  .dot {
    display: flex;
    align-items: center;
    justify-content: center;
    width: 20px;
  }

  .label {
    flex: 1;
    text-align: left;
  }

  hr {
    width: 100%;
    margin: var(--space-4) 0;
    border: none;
    border-top: 1px solid var(--line);
  }

  button:hover,
  button:focus {
    outline: none;
    background: var(--hover);
  }
</style>
