<script lang="ts">
  let { children } = $props();
</script>

<div class="page">
  <div class="card">
    <div class="brand">
      <img src="/logo.svg" alt="" width="48" height="48" />
      Hollow
    </div>
    {@render children()}
  </div>
</div>

<style>
  .page {
    display: flex;
    align-items: center;
    justify-content: center;
    height: 100vh;
    padding: var(--space-24);
    overflow: auto;
    background: var(--bg);
  }

  .card {
    display: flex;
    flex-direction: column;
    gap: var(--space-24);
    width: 100%;
    max-width: 400px;
    margin: auto;
    padding: var(--space-32);
    border: 1px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface);
  }

  .brand {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    font-weight: 600;
    letter-spacing: -0.01em;
  }

  /* Shared by the server, login and register forms. */
  .card :global(h1) {
    font-size: var(--font-size-xl);
    line-height: var(--line-height-xl);
  }

  .card :global(form) {
    display: flex;
    flex-direction: column;
    gap: var(--space-16);
  }

  .card :global(.field) {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  .card :global(label) {
    font-weight: 500;
  }

  .card :global(.hint),
  .card :global(.alt) {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }

  .card :global(.error) {
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--bad);
  }

  .card :global(input[aria-invalid="true"]) {
    border-color: var(--bad);
  }

  .card :global(button.primary) {
    margin-top: var(--space-8);
  }

  .card :global(.server) {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-8);
    padding: var(--space-8) var(--space-16);
    border-radius: var(--radius-sm);
    background: var(--surface-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
    color: var(--text-2);
  }

  .card :global(.server strong) {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    color: var(--text);
    font-weight: 500;
  }
</style>
