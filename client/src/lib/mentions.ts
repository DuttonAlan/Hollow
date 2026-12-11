// Mentions are written as @username in a message's text; usernames never change. Known users show as their display
// name, and a mention of the signed-in user highlights the message and notifies even in a muted conversation.
import { people } from "#lib/people.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { User } from "#lib/types.ts";

/** Characters of usernames, which are lower-case. */
const USERNAME_CHAR = /[a-z0-9._-]/i;
/** What may come right before the @, so that addresses like jo@example.com aren't mentions. */
const BEFORE = /[^\p{L}\p{N}_.@-]/u;

export interface Mention {
  user: User;
  isMe: boolean;
}

/** The user an @username stands for, if there is one. */
export function resolveMention(username: string): Mention | undefined {
  const user = people.byUsername(username);
  return user && { user, isMe: user.id === session.user?.id };
}

/**
 * Reads a mention at `at` (the @) in `text`: the longest username there that `resolve` knows. A sentence can end right
 * after a mention, so a trailing '.', '-' or '_' is only part of it if that username exists.
 */
export function mentionAt<T>(text: string, at: number, resolve: (username: string) => T | undefined): { end: number; found: T } | null {
  if (text[at] !== "@" || (at > 0 && !BEFORE.test(text[at - 1]))) return null;
  let end = at + 1;
  while (end < text.length && USERNAME_CHAR.test(text[end])) end++;
  for (; end > at + 1; end--) {
    const found = resolve(text.slice(at + 1, end));
    if (found !== undefined) return { end, found };
    if (!/[._-]/.test(text[end - 1])) break;
  }
  return null;
}

/** Whether the text mentions the user. Code isn't told apart from other text. */
export function mentions(text: string, username: string): boolean {
  const name = username.toLowerCase();
  for (let at = text.indexOf("@"); at >= 0; at = text.indexOf("@", at + 1)) {
    if (mentionAt(text, at, (u) => (u.toLowerCase() === name ? true : undefined))) return true;
  }
  return false;
}

/** The @query being typed right before the caret, for suggesting users, or null if there is none. */
export function mentionQuery(text: string, caret: number): { start: number; query: string } | null {
  let start = caret;
  while (start > 0 && USERNAME_CHAR.test(text[start - 1])) start--;
  if (start === 0 || text[start - 1] !== "@") return null;
  const at = start - 1;
  if (at > 0 && !BEFORE.test(text[at - 1])) return null;
  return { start: at, query: text.slice(start, caret).toLowerCase() };
}
