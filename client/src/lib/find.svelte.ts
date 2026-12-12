// Finding messages again: the panel beside a conversation with its search, its pins and its images, and jumping to
// a message.
import { goto } from "$app/navigation";
import { errorMessage } from "#lib/api.ts";
import { chat } from "#lib/chat.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { Message, MessageDeletedData, SearchResults } from "#lib/types.ts";

/** Wait this long after the last keystroke before searching. */
const SEARCH_DELAY_MS = 300;
const PAGE_SIZE = 25;
/** As the server allows. */
export const MAX_QUERY_LENGTH = 200;

export type FindPanel = "search" | "pins" | "gallery";
export type SearchScope = "conversation" | "all";

interface Search {
  query: string;
  /** Null when searching all conversations. */
  conversationId: string | null;
}

class Find {
  /** What the panel beside the conversation shows, or null while it is closed. */
  panel = $state<FindPanel | null>(null);
  /** Goes up each time the search is asked for, so its field takes the focus even if the panel was open. */
  focusRequests = $state(0);

  query = $state("");
  scope = $state<SearchScope>("conversation");
  /** What the results are for, or null before the first search. */
  searched = $state<Search | null>(null);
  /** Newest first. */
  results = $state<Message[]>([]);
  hasMore = $state(false);
  loading = $state(false);
  error = $state<string | null>(null);

  /** The message to scroll to once the message list of its conversation shows. */
  target = $state<{ conversationId: string; messageId: string } | null>(null);

  #timer: ReturnType<typeof setTimeout> | undefined;
  /** Goes up with each search, so an answer to an older one is dropped. */
  #version = 0;

  constructor() {
    gateway.on<Message>("message.updated", ({ id, content, editedAt }) => {
      const message = this.results.find((m) => m.id === id);
      if (message) Object.assign(message, { content, editedAt });
    });
    gateway.on<MessageDeletedData>("message.deleted", ({ id }) => {
      this.results = this.results.filter((m) => m.id !== id);
    });
  }

  /** The words the results match, for marking them. */
  get words(): string[] {
    return this.searched?.query.split(/\s+/).filter(Boolean) ?? [];
  }

  open(panel: FindPanel) {
    this.panel = panel;
    if (panel === "search") this.focusRequests++;
  }

  toggle(panel: FindPanel) {
    if (this.panel === panel) this.close();
    else this.open(panel);
  }

  close() {
    this.panel = null;
  }

  /** Searches after a short pause, or right away. Searching in one conversation needs its ID. */
  schedule(conversationId: string | null, now = false) {
    clearTimeout(this.#timer);
    const search = { query: this.query.trim(), conversationId: this.scope === "all" ? null : conversationId };
    if (!search.query) {
      this.#version++;
      this.searched = null;
      this.results = [];
      this.hasMore = false;
      this.loading = false;
      this.error = null;
      return;
    }
    if (this.searched && sameSearch(this.searched, search) && !this.error) return;
    if (now) void this.#run(search);
    else this.#timer = setTimeout(() => void this.#run(search), SEARCH_DELAY_MS);
  }

  /** Loads the next older results. */
  async more() {
    const last = this.results.at(-1);
    if (!this.searched || !this.hasMore || this.loading || !last) return;
    await this.#run(this.searched, last.id);
  }

  /** Opens the message's conversation and scrolls to the message. */
  async jump(conversationId: string, messageId: string) {
    this.target = { conversationId, messageId };
    await goto(`/c/${conversationId}`);
  }

  reset() {
    clearTimeout(this.#timer);
    this.#version++;
    this.panel = null;
    this.query = "";
    this.scope = "conversation";
    this.searched = null;
    this.results = [];
    this.hasMore = false;
    this.loading = false;
    this.error = null;
    this.target = null;
  }

  async #run(search: Search, before?: string) {
    const version = ++this.#version;
    this.loading = true;
    this.error = null;
    const params = new URLSearchParams({ q: search.query, limit: `${PAGE_SIZE}` });
    if (search.conversationId) params.set("conversationId", search.conversationId);
    if (before) params.set("before", before);
    try {
      const found = await session.api<SearchResults>(`/search/messages?${params}`);
      if (version !== this.#version) return;
      chat.remember(found.users);
      const messages = found.messages.filter((m) => !chat.isDeleted(m.id));
      this.results = before ? [...this.results, ...messages] : messages;
      this.hasMore = found.hasMore;
      this.searched = search;
    } catch (e) {
      if (version !== this.#version) return;
      this.error = errorMessage(e);
      if (!before) {
        this.searched = search;
        this.results = [];
        this.hasMore = false;
      }
    }
    this.loading = false;
  }
}

function sameSearch(a: Search, b: Search): boolean {
  return a.query === b.query && a.conversationId === b.conversationId;
}

export const find = new Find();
