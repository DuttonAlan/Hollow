<script lang="ts">
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import { saveSettings, settings } from "#lib/settings.svelte.ts";
</script>

<SettingsHeader
  title="Notifications"
  description="How Hollow tells you about messages and calls. Conversations you turned notifications off for stay quiet unless you're mentioned, and so does everything while you're in Do not disturb."
/>

<section>
  <h2 class="label">Desktop notifications</h2>
  <div class="options">
    <label class="option">
      <input
        type="checkbox"
        checked={settings.notifications}
        onchange={(e) => saveSettings({ notifications: e.currentTarget.checked })}
      />
      <span class="option-text">
        Show notifications
        <span class="hint">For messages and calls while Hollow isn't in front.</span>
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
</section>

<section>
  <h2 class="label">Sounds</h2>
  <div class="options">
    <label class="option">
      <input
        type="checkbox"
        checked={settings.messageSound}
        onchange={(e) => saveSettings({ messageSound: e.currentTarget.checked })}
      />
      <span class="option-text">
        New messages
        <span class="hint">Not for the conversation you're looking at.</span>
      </span>
    </label>
    <label class="option">
      <input
        type="checkbox"
        checked={settings.callSounds}
        onchange={(e) => saveSettings({ callSounds: e.currentTarget.checked })}
      />
      <span class="option-text">
        People joining or leaving your call
      </span>
    </label>
  </div>
</section>
