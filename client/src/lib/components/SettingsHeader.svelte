<script lang="ts">
  // The heading of a settings section: its title and one line on what it is about.
  let { title, description }: { title: string; description: string } = $props();
</script>

<header>
  <h1>{title}</h1>
  <p>{description}</p>
</header>

<style>
  header {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  h1 {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
  }

  p {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }
</style>
