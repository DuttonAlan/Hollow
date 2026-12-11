<script lang="ts">
  import HomeCall from "#lib/components/HomeCall.svelte";
  import PeopleList from "#lib/components/PeopleList.svelte";
  import UnreadList from "#lib/components/UnreadList.svelte";
  import { calls } from "#lib/calls.svelte.ts";
  import { people } from "#lib/people.svelte.ts";
  import { presence } from "#lib/presence.svelte.ts";

  const online = $derived(people.others.filter((u) => presence.isOnline(u.id)).length);
</script>

<header>
  <h1>Home</h1>
  {#if people.others.length}
    <span class="count">{online} of {people.others.length} people online</span>
  {/if}
</header>

<div class="home">
  {#if calls.all.length}
    <section class="now" aria-labelledby="now-title">
      <h2 id="now-title">Happening now</h2>
      {#each calls.all as call (call.id)}
        <HomeCall {call} />
      {/each}
    </section>
  {/if}

  <div class="columns">
    <div class="people"><PeopleList /></div>
    <div class="unread"><UnreadList /></div>
  </div>
</div>

<style>
  header {
    display: flex;
    align-items: center;
    gap: var(--space-16);
    flex-shrink: 0;
    height: 64px;
    padding: 0 var(--space-24);
    border-bottom: 1px solid var(--line);
  }

  h1 {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
  }

  .count {
    color: var(--text-2);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-sm);
  }

  .home {
    display: flex;
    flex-direction: column;
    gap: var(--space-32);
    width: 100%;
    max-width: 1080px;
    padding: var(--space-24);
  }

  .now {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  h2 {
    font-size: var(--font-size-md);
    line-height: var(--line-height-md);
    letter-spacing: normal;
  }

  /* Side by side on wide windows, People wider; stacked on narrow ones. */
  .columns {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-start;
    gap: var(--space-32);
  }

  .people {
    flex: 3 1 400px;
    min-width: 0;
  }

  .unread {
    flex: 2 1 320px;
    min-width: 0;
  }
</style>
