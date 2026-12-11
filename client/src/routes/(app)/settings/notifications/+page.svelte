<script lang="ts">
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { saveSettings, settings } from "#lib/settings.svelte.ts";
</script>

<SettingsHeader
  title="Notifications"
  description="Shown on your desktop for messages and calls while Hollow isn't in front."
/>

<div class="options">
  <label class="option">
    <input
      type="checkbox"
      checked={settings.notifications}
      onchange={(e) => saveSettings({ notifications: e.currentTarget.checked })}
    />
    <span class="option-text">
      Desktop notifications
      <span class="hint">Conversations you turned notifications off for stay quiet either way, and so does everything while you're in Do not disturb.</span>
    </span>
  </label>
  <label class="option">
    <input
      type="checkbox"
      checked={settings.notificationSound}
      disabled={!settings.notifications}
      onchange={(e) => saveSettings({ notificationSound: e.currentTarget.checked })}
    />
    <span class="option-text">
      Sound
      <span class="hint">Plays your system's notification sound.</span>
    </span>
  </label>
  <label class="option">
    <input
      type="checkbox"
      checked={settings.notificationText}
      disabled={!settings.notifications}
      onchange={(e) => saveSettings({ notificationText: e.currentTarget.checked })}
    />
    <span class="option-text">
      Show message text
      <span class="hint">When off, notifications only say who wrote, for when others can see your screen.</span>
    </span>
  </label>
</div>
