const time = new Intl.DateTimeFormat(undefined, { hour: "numeric", minute: "2-digit" });
const date = new Intl.DateTimeFormat(undefined, { day: "numeric", month: "short" });
const dateWithYear = new Intl.DateTimeFormat(undefined, { day: "numeric", month: "short", year: "numeric" });
const full = new Intl.DateTimeFormat(undefined, { dateStyle: "full", timeStyle: "short" });

function sameDay(a: Date, b: Date) {
  return a.toDateString() === b.toDateString();
}

/** "14:05" today, "Yesterday 14:05", otherwise "3 Dec 14:05". */
export function formatMessageTime(iso: string): string {
  const d = new Date(iso);
  const now = new Date();
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (sameDay(d, now)) return time.format(d);
  if (sameDay(d, yesterday)) return `Yesterday ${time.format(d)}`;
  return `${(d.getFullYear() === now.getFullYear() ? date : dateWithYear).format(d)} ${time.format(d)}`;
}

/** "14:05" today, otherwise "3 Dec". For the conversation list. */
export function formatShortTime(iso: string): string {
  const d = new Date(iso);
  const now = new Date();
  if (sameDay(d, now)) return time.format(d);
  return (d.getFullYear() === now.getFullYear() ? date : dateWithYear).format(d);
}

export function formatFullTime(iso: string): string {
  return full.format(new Date(iso));
}

/** Up to two initials from a display name. */
export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  const letters = parts.length > 1 ? [parts[0], parts[parts.length - 1]] : [parts[0] ?? "?"];
  return letters.map((p) => [...p][0]?.toUpperCase() ?? "").join("").slice(0, 2) || "?";
}
