// Basic markdown for messages: emphasis, strikethrough, code, code blocks, quotes, lists, links, mentions and the
// server's own emoji.
// Raw HTML is never passed through (html: false) and markdown-it rejects javascript: and similar links,
// so the output is safe to insert with {@html}.
import MarkdownIt from "markdown-it";
import { mentionAt, type Mention } from "#lib/mentions.ts";

const md = new MarkdownIt("zero", { html: false, linkify: true, breaks: true }).enable([
  "emphasis",
  "strikethrough",
  "backticks",
  "fence",
  "blockquote",
  "list",
  "link",
  "autolink",
  "linkify",
  "newline",
  "escape",
  "entity",
]);

// @username of a known user. The token keeps the user, so rendering doesn't look them up again.
md.inline.ruler.before("emphasis", "mention", (state, silent) => {
  const resolve = (state.env as MarkdownEnv).resolveMention;
  if (!resolve) return false;
  const mention = mentionAt(state.src, state.pos, resolve);
  if (!mention) return false;
  if (!silent) state.push("mention", "", 0).meta = { mention: mention.found };
  state.pos = mention.end;
  return true;
});

md.renderer.rules.mention = (tokens, idx) => {
  const { user, isMe } = (tokens[idx].meta as { mention: Mention }).mention;
  const escape = md.utils.escapeHtml;
  return `<span class="mention${isMe ? " me" : ""}" data-user-id="${escape(user.id)}" title="@${escape(user.username)}">@${escape(user.displayName)}</span>`;
};

// :name: of a custom emoji. Its picture is a blob URL; until it has been fetched, an empty box keeps its place.
const CUSTOM_EMOJI = /^:([a-z0-9_]{2,30}):/;
md.inline.ruler.before("emphasis", "custom_emoji", (state, silent) => {
  const resolve = (state.env as MarkdownEnv).resolveEmoji;
  if (!resolve || state.src.charCodeAt(state.pos) !== 0x3a /* : */) return false;
  const match = CUSTOM_EMOJI.exec(state.src.slice(state.pos, state.pos + 32));
  const found = match ? resolve(match[1]) : undefined;
  if (!match || !found) return false;
  if (!silent) state.push("custom_emoji", "", 0).meta = { name: match[1], url: found.url };
  state.pos += match[0].length;
  return true;
});

md.renderer.rules.custom_emoji = (tokens, idx) => {
  const { name, url } = tokens[idx].meta as { name: string; url?: string };
  const escape = md.utils.escapeHtml;
  return url
    ? `<img class="custom-emoji" src="${escape(url)}" alt=":${escape(name)}:" title=":${escape(name)}:" draggable="false">`
    : `<span class="custom-emoji" role="img" aria-label=":${escape(name)}:"></span>`;
};

// Links open in the system browser; the app's click handler picks them up by target="_blank".
md.renderer.rules.link_open = (tokens, idx, options, _env, self) => {
  tokens[idx].attrSet("target", "_blank");
  tokens[idx].attrSet("rel", "noreferrer noopener");
  return self.renderToken(tokens, idx, options);
};

// A type rather than an interface, so it fits markdown-it's open `Env` record.
type MarkdownEnv = {
  /** Shows mentions of the users it knows. Without it, @username stays text. */
  resolveMention?: (username: string) => Mention | undefined;
  /** Shows the custom emoji it knows, with their picture's URL once it is here. Without it, :name: stays text. */
  resolveEmoji?: (name: string) => { url?: string } | undefined;
};

export function renderMarkdown(text: string, env: MarkdownEnv = {}): string {
  return md.render(text, env);
}
