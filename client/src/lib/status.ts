// Words for statuses, and the choices for when a custom status clears itself.
import { formatTime, sameDay } from "#lib/format.ts";
import type { Availability, CustomStatus } from "#lib/types.ts";

/** Null means offline. */
export function availabilityLabel(availability: Availability | null): string {
  if (!availability) return "Offline";
  return { online: "Online", away: "Away", doNotDisturb: "Do not disturb" }[availability];
}

/** What the availability does, for choosing one. */
export const availabilityHints: Record<Availability, string> = {
  online: "Others see that you're here.",
  away: "Others see that you may not answer soon.",
  doNotDisturb: "No notifications, and calls don't ring.",
};

/** The custom status unless its time is up and the server hasn't cleared it yet. */
export function activeStatus(status: CustomStatus | null | undefined): CustomStatus | null {
  if (!status || (status.expiresAt && Date.parse(status.expiresAt) <= Date.now())) return null;
  return status;
}

/** "🎮 Playing until 10". */
export function statusText(status: CustomStatus): string {
  return [status.emoji, status.text].filter(Boolean).join(" ");
}

/** "Until 18:30", or with the day if it isn't today. */
export function expiryLabel(expiresAt: string): string {
  const at = new Date(expiresAt);
  if (sameDay(at, new Date())) return `Until ${formatTime(expiresAt)}`;
  return `Until ${at.toLocaleDateString(undefined, { weekday: "long" })} ${formatTime(expiresAt)}`;
}

export interface ClearAfter {
  label: string;
  /** The time it clears, from now; null for never. */
  at: () => Date | null;
}

export const clearAfterChoices: ClearAfter[] = [
  { label: "Don't clear", at: () => null },
  { label: "30 minutes", at: () => new Date(Date.now() + 30 * 60_000) },
  { label: "1 hour", at: () => new Date(Date.now() + 60 * 60_000) },
  { label: "4 hours", at: () => new Date(Date.now() + 4 * 60 * 60_000) },
  {
    label: "Today",
    at: () => {
      const midnight = new Date();
      midnight.setHours(24, 0, 0, 0);
      return midnight;
    },
  },
];

/** Ready-made statuses to start from. */
export const suggestions: { emoji: string; text: string }[] = [
  { emoji: "🎮", text: "Playing" },
  { emoji: "🍕", text: "Eating" },
  { emoji: "📚", text: "Studying" },
  { emoji: "💤", text: "Sleeping" },
];

const segmenter = new Intl.Segmenter(undefined, { granularity: "grapheme" });

function graphemes(text: string): string[] {
  return [...segmenter.segment(text)].map((s) => s.segment);
}

/** Common emoji for the picker. Any other one can be typed or picked with the system's emoji panel. */
export const commonEmoji = graphemes(
  "😀😂😊😍😎🤔😴🥳😭😤🤒🤯" + "🎮🎧🎵📺🎬📚💻🏠🚗✈️🏃🏋️" + "🍕🍔☕🍺🎂🍿🌙☀️🌧️❄️🔥⭐" + "❤️👍👋🙏🎉💤🤫📞🚫⏰🛠️🐶",
);

/** The last character as the user sees it, so typing or picking a new emoji replaces the one before. */
export function lastGrapheme(text: string): string {
  return graphemes(text.trim()).at(-1) ?? "";
}
