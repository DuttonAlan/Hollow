// Basic markdown for messages: emphasis, strikethrough, code, code blocks, quotes, lists and links.
// Raw HTML is never passed through (html: false) and markdown-it rejects javascript: and similar links,
// so the output is safe to insert with {@html}.
import MarkdownIt from "markdown-it";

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

// Links open in the system browser; the app's click handler picks them up by target="_blank".
md.renderer.rules.link_open = (tokens, idx, options, _env, self) => {
  tokens[idx].attrSet("target", "_blank");
  tokens[idx].attrSet("rel", "noreferrer noopener");
  return self.renderToken(tokens, idx, options);
};

export function renderMarkdown(text: string): string {
  return md.render(text);
}
