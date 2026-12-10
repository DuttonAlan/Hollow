<div class="empty">
  <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 5h16v11H9l-5 4z" /></svg>
  <h1>No conversations yet</h1>
  <p>Accounts and chats arrive in M1.</p>
</div>

<style>
  .empty {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: var(--space-8);
    height: 100%;
    text-align: center;
    color: var(--text-2);
  }

  svg {
    width: 48px;
    height: 48px;
    margin-bottom: var(--space-8);
    fill: none;
    stroke: var(--accent);
    stroke-width: 1.5;
    stroke-linejoin: round;
  }

  h1 {
    font-size: var(--font-size-lg);
    line-height: var(--line-height-lg);
    color: var(--text);
  }
</style>
