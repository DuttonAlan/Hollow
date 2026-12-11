<script lang="ts">
  import { ApiError, errorMessage } from "#lib/api.ts";
  import Avatar, { AVATAR_COLORS } from "#lib/components/Avatar.svelte";
  import CropDialog, { PICTURE_TYPES } from "#lib/components/CropDialog.svelte";
  import SettingsHeader from "#lib/components/SettingsHeader.svelte";
  import StatusDialog from "#lib/components/StatusDialog.svelte";
  import StatusDot from "#lib/components/StatusDot.svelte";
  import { removeAvatar, setAvailability, setAvatar, setAvatarColor, setDisplayName } from "#lib/profile.ts";
  import { session } from "#lib/session.svelte.ts";
  import { activeStatus, availabilityHints, availabilityLabel, expiryLabel, statusText } from "#lib/status.ts";
  import type { Availability } from "#lib/types.ts";

  const DISPLAY_NAME_MAX_LENGTH = 64;
  const PASSWORD_MIN_LENGTH = 8;
  const availabilities: Availability[] = ["online", "away", "doNotDisturb"];
  // In the order of --avatar-1 to --avatar-8.
  const colorNames = ["Orange", "Pink", "Blue", "Slate", "Purple", "Green", "Red", "Gold"];
  const colors = Array.from({ length: AVATAR_COLORS }, (_, i) => i + 1);

  let picking = $state<HTMLInputElement>();
  let picture = $state<File | null>(null);
  let cropping = $state(false);
  let pictureError = $state<string | null>(null);

  let colorError = $state<string | null>(null);

  let displayName = $state(session.user?.displayName ?? "");
  let nameResult = $state<{ ok: boolean; message: string } | null>(null);
  const nameChanged = $derived(!!displayName.trim() && displayName.trim() !== session.user?.displayName);

  let settingStatus = $state(false);
  let statusError = $state<string | null>(null);
  const custom = $derived(activeStatus(session.user?.customStatus));

  let currentPassword = $state("");
  let newPassword = $state("");
  let repeatPassword = $state("");
  let passwordResult = $state<{ ok: boolean; message: string } | null>(null);
  let busy = $state(false);

  function choose(e: Event & { currentTarget: HTMLInputElement }) {
    picture = e.currentTarget.files?.[0] ?? null;
    e.currentTarget.value = "";
    if (picture) cropping = true;
  }

  async function remove() {
    pictureError = null;
    try {
      await removeAvatar();
    } catch (e) {
      pictureError = errorMessage(e);
    }
  }

  async function chooseColor(color: number) {
    colorError = null;
    try {
      await setAvatarColor(color);
    } catch (e) {
      colorError = errorMessage(e);
    }
  }

  async function saveName(e: SubmitEvent) {
    e.preventDefault();
    if (!nameChanged) return;
    nameResult = null;
    try {
      await setDisplayName(displayName.trim());
      nameResult = { ok: true, message: "Saved." };
    } catch (e) {
      nameResult = { ok: false, message: (e instanceof ApiError && e.field("displayName")) || errorMessage(e) };
    }
  }

  async function changeAvailability(availability: Availability) {
    statusError = null;
    try {
      await setAvailability(availability);
    } catch (e) {
      statusError = errorMessage(e);
    }
  }

  async function changePassword(e: SubmitEvent) {
    e.preventDefault();
    passwordResult = null;
    if (newPassword !== repeatPassword) {
      passwordResult = { ok: false, message: "The new passwords don't match." };
      return;
    }
    busy = true;
    try {
      await session.changePassword(currentPassword, newPassword);
      currentPassword = newPassword = repeatPassword = "";
      passwordResult = { ok: true, message: "Password changed. Your other devices have to sign in again." };
    } catch (e) {
      passwordResult = {
        ok: false,
        message: (e instanceof ApiError && (e.field("currentPassword") ?? e.field("newPassword"))) || errorMessage(e),
      };
    } finally {
      busy = false;
    }
  }
</script>

<SettingsHeader title="Profile" description="How others see you on this server." />

{#if session.user}
  <section>
    <div class="card">
      <Avatar id={session.user.id} name={session.user.displayName} size={96} />
      <span class="who">
        <strong>{session.user.displayName}</strong>
        <span class="hint">@{session.user.username}</span>
        <span class="picture">
          <button onclick={() => picking?.click()}>{session.user.avatarId ? "Change picture" : "Add a picture"}</button>
          {#if session.user.avatarId}<button onclick={remove}>Remove</button>{/if}
        </span>
      </span>
      {#if session.user.isAdmin}<span class="badge">Admin</span>{/if}
    </div>
    <input bind:this={picking} type="file" accept={PICTURE_TYPES} onchange={choose} hidden />
    {#if pictureError}<p class="hint error" role="alert">{pictureError}</p>{/if}
    {#if session.user.isAdmin}
      <p class="hint">Admins can invite friends to this server.</p>
    {/if}
  </section>

  <section>
    <span class="label" id="color-label">Color</span>
    <div class="swatches" role="radiogroup" aria-labelledby="color-label">
      {#each colors as color (color)}
        <label class="swatch" style:background="var(--avatar-{color})" title={colorNames[color - 1]}>
          <input
            type="radio"
            name="avatar-color"
            aria-label={colorNames[color - 1]}
            checked={session.user.avatarColor === color}
            onchange={() => chooseColor(color)}
          />
        </label>
      {/each}
    </div>
    <p class="hint" class:error={!!colorError} role={colorError ? "alert" : undefined}>
      {colorError ?? (session.user.avatarId ? "Shown behind your initial when you remove your picture." : "Shown behind your initial.")}
    </p>
  </section>

  <form onsubmit={saveName}>
    <label class="label" for="display-name">Display name</label>
    <div class="row">
      <input id="display-name" bind:value={displayName} maxlength={DISPLAY_NAME_MAX_LENGTH} autocomplete="off" />
      <button type="submit" class="primary" disabled={!nameChanged}>Save</button>
    </div>
    <p class="hint" class:ok={nameResult?.ok} class:error={nameResult && !nameResult.ok} role="status">
      {nameResult?.message ?? "Your username stays the same."}
    </p>
  </form>

  <section>
    <span class="label" id="status-label">Status</span>
    <div class="row">
      <span class="current">
        {#if custom}
          {statusText(custom)}
          {#if custom.expiresAt}<span class="hint">· {expiryLabel(custom.expiresAt)}</span>{/if}
        {:else}
          <span class="hint">No status</span>
        {/if}
      </span>
      <button onclick={() => (settingStatus = true)}>{custom ? "Change" : "Set a status"}</button>
    </div>
    <div class="options" role="radiogroup" aria-labelledby="status-label">
      {#each availabilities as availability (availability)}
        <label class="option">
          <input
            type="radio"
            name="availability"
            checked={session.user.availability === availability}
            onchange={() => changeAvailability(availability)}
          />
          <StatusDot status={availability} size={12} label={false} />
          <span class="option-text">
            {availabilityLabel(availability)}
            <span class="hint">{availabilityHints[availability]}</span>
          </span>
        </label>
      {/each}
    </div>
    {#if statusError}<p class="hint error" role="alert">{statusError}</p>{/if}
  </section>

  <form onsubmit={changePassword}>
    <span class="label">Password</span>
    <input
      type="password"
      bind:value={currentPassword}
      placeholder="Current password"
      aria-label="Current password"
      autocomplete="current-password"
      required
    />
    <input
      type="password"
      bind:value={newPassword}
      placeholder="New password"
      aria-label="New password"
      autocomplete="new-password"
      minlength={PASSWORD_MIN_LENGTH}
      required
    />
    <input
      type="password"
      bind:value={repeatPassword}
      placeholder="New password again"
      aria-label="New password again"
      autocomplete="new-password"
      required
    />
    <div class="row">
      <p class="hint" class:ok={passwordResult?.ok} class:error={passwordResult && !passwordResult.ok} role="status">
        {passwordResult?.message ?? `At least ${PASSWORD_MIN_LENGTH} characters. Your other devices are signed out.`}
      </p>
      <button type="submit" class="primary" disabled={busy}>Change password</button>
    </div>
  </form>

  <CropDialog
    bind:open={cropping}
    file={picture}
    onsave={async (crop) => {
      if (picture) await setAvatar(picture, crop);
    }}
  />
  <StatusDialog bind:open={settingStatus} />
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

  .picture {
    display: flex;
    gap: var(--space-8);
    margin-top: var(--space-8);
  }

  .badge {
    align-self: flex-start;
    padding: 0 var(--space-8);
    border-radius: var(--radius-sm);
    background: var(--accent-soft);
    color: var(--accent);
    font-size: var(--font-size-sm);
    line-height: var(--line-height-md);
    font-weight: 500;
  }

  .swatches {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
  }

  .swatch {
    position: relative;
    width: var(--control);
    height: var(--control);
    border-radius: 50%;
    cursor: pointer;
  }

  .swatch input {
    position: absolute;
    opacity: 0;
    pointer-events: none;
  }

  .swatch:has(input:checked) {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
  }

  .swatch:has(input:focus-visible) {
    outline: 2px solid var(--text);
    outline-offset: 2px;
  }

  form {
    display: flex;
    flex-direction: column;
    gap: var(--space-8);
  }

  .current {
    flex: 1;
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .row p {
    flex: 1;
  }
</style>
