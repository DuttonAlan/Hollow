<script lang="ts">
  import Avatar from "#lib/components/Avatar.svelte";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { session } from "#lib/session.svelte.ts";
</script>

<SettingsHeader title="Profile" description="How others see you on this server." />

{#if session.user}
  <div class="card">
    <Avatar id={session.user.id} name={session.user.displayName} size={64} />
    <span class="who">
      <strong>{session.user.displayName}</strong>
      <span class="hint">@{session.user.username}</span>
    </span>
    {#if session.user.isAdmin}<span class="badge">Admin</span>{/if}
  </div>
  {#if session.user.isAdmin}
    <p class="hint">Admins can invite friends to this server.</p>
  {/if}
{/if}

<style>
  .card {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    padding: var(--space-16);
    border: 1px solid var(--line);
    border-radius: var(--radius);
  }

  .who {
    display: flex;
    flex: 1;
    flex-direction: column;
    min-width: 0;
  }

  strong {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    font-weight: 600;
  }

  .badge {
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    background: var(--accent-soft);
    color: var(--accent);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-md);
    font-weight: 500;
  }
</style>
