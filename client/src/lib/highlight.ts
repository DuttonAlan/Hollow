// Marking the words of a search in a result, as the server matches them: anywhere, in any case.

export interface Part {
  text: string;
  /** One of the words. */
  match: boolean;
}

/** Show this much of the text before the first match at most, so the match is in view. */
const LEAD = 40;

/** The text in parts, with the matches of the words marked. Starts shortly before the first match. */
export function highlight(text: string, words: string[]): Part[] {
  // Longer words first, so "invoice" isn't cut short by "in".
  const alternatives = [...words].sort((a, b) => b.length - a.length).map((w) => w.replace(/[.*+?^${}()|[\]\\]/g, "\\$&"));
  const pattern = alternatives.length ? new RegExp(alternatives.join("|"), "giu") : null;
  const first = pattern ? text.search(pattern) : -1;
  let start = 0;
  if (first > LEAD) {
    // Start at a word, after the cut.
    const space = text.indexOf(" ", first - LEAD);
    start = space >= 0 && space < first ? space + 1 : first - LEAD;
  }
  const shown = (start > 0 ? "…" : "") + text.slice(start);
  if (!pattern) return [{ text: shown, match: false }];

  const parts: Part[] = [];
  let at = 0;
  for (const found of shown.matchAll(pattern)) {
    if (!found[0]) continue;
    if (found.index > at) parts.push({ text: shown.slice(at, found.index), match: false });
    parts.push({ text: found[0], match: true });
    at = found.index + found[0].length;
  }
  if (at < shown.length) parts.push({ text: shown.slice(at), match: false });
  return parts;
}
