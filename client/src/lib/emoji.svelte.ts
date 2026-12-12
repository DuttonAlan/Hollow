// The emoji to pick from, with names and keywords for searching, and the ones the user picked recently.
// The data comes from emojibase and is bundled with the app; it is loaded the first time a picker opens.

export interface Emoji {
  emoji: string;
  /** "thumbs up". */
  label: string;
  tags: string[];
}

export interface EmojiGroup {
  label: string;
  emoji: Emoji[];
}

interface EmojibaseEntry {
  emoji: string;
  label: string;
  tags?: string[];
  group?: number;
  version: number;
}

/** emojibase's groups by number. Group 2 holds skin tones and hair styles that only exist as parts of others. */
const GROUPS: Record<number, string> = {
  0: "Smileys & emotion",
  1: "People & body",
  3: "Animals & nature",
  4: "Food & drink",
  5: "Travel & places",
  6: "Activities",
  7: "Objects",
  8: "Symbols",
  9: "Flags",
};

/** Newer emoji don't show on all supported versions of macOS and Windows yet. */
const MAX_EMOJI_VERSION = 15;

const RECENT_KEY = "hollow.recentEmoji";
const MAX_RECENT = 24;
/** Shown under "Recently used" until the user has picked some. */
const STARTERS = ["👍", "❤️", "😂", "😮", "😢", "🙏", "🎉", "🔥", "👀", "✅"];

let loading: Promise<EmojiGroup[]> | undefined;

/** All emoji by group, in Unicode's order. Loads them the first time. */
export function loadEmoji(): Promise<EmojiGroup[]> {
  loading ??= import("emojibase-data/en/data.json").then(({ default: data }) => {
    const groups = new Map<number, Emoji[]>();
    for (const entry of data as EmojibaseEntry[]) {
      if (entry.group === undefined || !(entry.group in GROUPS) || entry.version > MAX_EMOJI_VERSION) continue;
      const list = groups.get(entry.group) ?? [];
      list.push({ emoji: entry.emoji, label: entry.label, tags: entry.tags ?? [] });
      groups.set(entry.group, list);
    }
    return [...groups].sort(([a], [b]) => a - b).map(([group, emoji]) => ({ label: GROUPS[group], emoji }));
  });
  return loading;
}

/** Emoji whose name or keywords have words starting with each word of the query, best matches first. */
export function searchEmoji(groups: EmojiGroup[], query: string): Emoji[] {
  const words = query.toLowerCase().split(/\s+/).filter(Boolean);
  if (words.length === 0) return [];
  const scored: { emoji: Emoji; score: number }[] = [];
  for (const group of groups) {
    for (const emoji of group.emoji) {
      const labelWords = emoji.label.toLowerCase().split(/[\s:,-]+/);
      const matches = (word: string) =>
        labelWords.some((w) => w.startsWith(word)) || emoji.tags.some((t) => t.startsWith(word));
      if (!words.every(matches)) continue;
      // Names that start with the query come first, then ones that contain it as a word.
      const label = emoji.label.toLowerCase();
      scored.push({ emoji, score: label.startsWith(words.join(" ")) ? 0 : labelWords.includes(words[0]) ? 1 : 2 });
    }
  }
  return scored.sort((a, b) => a.score - b.score).map((s) => s.emoji);
}

class RecentEmoji {
  list: string[] = $state(load());

  /** The recently used ones, or common ones before there are any. */
  get shown(): string[] {
    return this.list.length > 0 ? this.list : STARTERS;
  }

  use(emoji: string) {
    this.list = [emoji, ...this.list.filter((e) => e !== emoji)].slice(0, MAX_RECENT);
    try {
      localStorage.setItem(RECENT_KEY, JSON.stringify(this.list));
    } catch {
      // Not saved; it still works for this session.
    }
  }
}

function load(): string[] {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(RECENT_KEY) ?? "[]");
    return Array.isArray(saved) ? saved.filter((e): e is string => typeof e === "string") : [];
  } catch {
    return [];
  }
}

export const recentEmoji = new RecentEmoji();

const EMOJI = /\p{Extended_Pictographic}|\p{Regional_Indicator}|⃣/u;
const segmenter = new Intl.Segmenter(undefined, { granularity: "grapheme" });

/**
 * Whether the text is only one to `max` emoji, maybe with spaces between them. Such messages show larger. `isCustom`
 * tells which `:name:` are custom emoji.
 */
export function isOnlyEmoji(text: string, max = 3, isCustom: (name: string) => boolean = () => false): boolean {
  let count = 0;
  // Each custom one counts as one emoji.
  const unicode = text.replace(/:([a-z0-9_]{2,30}):/g, (written, name: string) => (isCustom(name) ? "⭐" : written));
  for (const { segment } of segmenter.segment(unicode)) {
    if (/^\s+$/.test(segment)) continue;
    if (!EMOJI.test(segment) || ++count > max) return false;
  }
  return count > 0;
}
