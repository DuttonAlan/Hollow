<script lang="ts">
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { saveSettings, settings, type Appearance } from "#lib/settings.svelte.ts";

  const themes: { value: Appearance; label: string; previews: ("dark" | "light")[] }[] = [
    { value: "dark", label: "Dark", previews: ["dark"] },
    { value: "light", label: "Light", previews: ["light"] },
    { value: "system", label: "Match system", previews: ["dark", "light"] },
  ];

  const listOptions = [
    { value: "separate", label: "Separate", hint: "Groups and direct messages each get their own category." },
    { value: "together", label: "Together", hint: "Everything in one list, most recently active first." },
  ] as const;
</script>

<SettingsHeader title="Appearance" description="How Hollow looks on this computer." />

<fieldset>
  <legend class="label">Theme</legend>
  <div class="themes">
    {#each themes as theme (theme.value)}
      <label class="theme" class:checked={settings.appearance === theme.value}>
        <span class="preview" aria-hidden="true">
          {#each theme.previews as preview (preview)}
            <!-- Each half takes its colors from that appearance, whichever one the app shows. -->
            <span class="half" data-appearance={preview}>
              <span class="side"><span class="bar"></span><span class="bar"></span><span class="bar"></span></span>
              <span class="main">
                <span class="bar" style:width="70%"></span>
                <span class="bar accent" style:width="50%"></span>
                <span class="field"></span>
              </span>
            </span>
          {/each}
        </span>
        <span class="name">
          <input
            type="radio"
            name="theme"
            value={theme.value}
            checked={settings.appearance === theme.value}
            onchange={() => saveSettings({ appearance: theme.value })}
          />
          {theme.label}
        </span>
      </label>
    {/each}
  </div>
  {#if settings.appearance === "system"}
    <p class="hint">Switches between light and dark with your system.</p>
  {/if}
</fieldset>

<fieldset>
  <legend class="label">Conversation list</legend>
  <div class="options">
    {#each listOptions as option (option.value)}
      <label class="option">
        <input
          type="radio"
          name="conversation-list"
          value={option.value}
          checked={settings.conversationList === option.value}
          onchange={() => saveSettings({ conversationList: option.value })}
        />
        <span class="option-text">
          {option.label}
          <span class="hint">{option.hint}</span>
        </span>
      </label>
    {/each}
  </div>
</fieldset>

<style>
  fieldset {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    min-width: 0;
    margin: 0;
    padding: 0;
    border: none;
  }

  legend {
    padding: 0 0 var(--space-8);
  }

  .themes {
    display: grid;
    grid-template-columns: repeat(3, minmax(0, 1fr));
    gap: var(--space-16);
  }

  .theme {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
    padding: var(--space-8);
    border: 2px solid var(--line);
    border-radius: var(--radius);
    background: var(--surface-2);
    cursor: pointer;
  }

  .theme:hover {
    border-color: var(--line-strong);
  }

  .theme.checked {
    border-color: var(--accent);
  }

  .theme:has(input:focus-visible) {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
  }

  .preview {
    display: flex;
    height: 96px;
    overflow: hidden;
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
  }

  .half {
    display: flex;
    flex: 1;
    min-width: 0;
  }

  .side,
  .main {
    display: flex;
    flex-direction: column;
    gap: 6px;
    padding: 10px 6px;
    background: var(--bg);
  }

  .side {
    width: 32%;
  }

  .main {
    flex: 1;
    justify-content: flex-end;
    padding: 10px 8px;
    background: var(--surface);
  }

  .bar {
    height: 6px;
    border-radius: 3px;
    background: var(--line-strong);
  }

  .bar.accent {
    background: var(--accent);
  }

  .field {
    height: 14px;
    border: 1px solid var(--line-strong);
    border-radius: 4px;
  }

  .name {
    display: flex;
    align-items: center;
    gap: var(--space-8);
    padding: 0 var(--space-4);
    font-weight: 500;
  }

  .name input {
    margin: 0;
  }

  .name input:focus-visible {
    outline: none;
  }
</style>
