// Changes the signed-in user makes to their own profile and status. Each answer is the new profile, which takes
// effect here at once; others, and the user's other devices, hear about it through the gateway.
import { people } from "#lib/people.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { Availability, CurrentUser } from "#lib/types.ts";

/** A square of a picture, in its pixels as shown. */
export interface Crop {
  x: number;
  y: number;
  size: number;
}

export interface StatusChange {
  availability: Availability;
  emoji: string | null;
  text: string | null;
  expiresAt: string | null;
}

export async function setDisplayName(displayName: string) {
  accept(await session.api<CurrentUser>("/users/me", { method: "PATCH", body: { displayName } }));
}

export async function setAvatar(file: File, crop: Crop) {
  accept(
    await session.upload<CurrentUser>("/users/me/avatar", file, {
      method: "PUT",
      fields: { cropX: `${crop.x}`, cropY: `${crop.y}`, cropSize: `${crop.size}` },
    }),
  );
}

/** 1 to `AVATAR_COLORS`. */
export async function setAvatarColor(color: number) {
  accept(await session.api<CurrentUser>("/users/me/avatar-color", { method: "PUT", body: { color } }));
}

export async function removeAvatar() {
  accept(await session.api<CurrentUser>("/users/me/avatar", { method: "DELETE" }));
}

export async function setStatus(change: StatusChange) {
  accept(await session.api<CurrentUser>("/users/me/status", { method: "PUT", body: change }));
}

/** Keeps the custom status. */
export async function setAvailability(availability: Availability) {
  const status = session.user?.customStatus;
  await setStatus({
    availability,
    emoji: status?.emoji ?? null,
    text: status?.text ?? null,
    expiresAt: status?.expiresAt ?? null,
  });
}

function accept(user: CurrentUser) {
  people.update(user);
}
