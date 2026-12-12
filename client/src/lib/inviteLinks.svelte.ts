// Invite links. An invite is shared as https://<server>/invite/<code>, a page on the Hollow server whose button opens
// hollow://invite?server=<server>&code=<code>. The system hands that to Hollow (tauri-plugin-deep-link), and this
// module turns it into the register form for that server with the code filled in.
import { goto } from "$app/navigation";
import { isTauri } from "@tauri-apps/api/core";
import { getCurrent, onOpenUrl } from "@tauri-apps/plugin-deep-link";
import { session } from "#lib/session.svelte.ts";
import { normalizeServerUrl, saveSettings } from "#lib/settings.svelte.ts";

export interface InviteLink {
  server: string;
  code: string;
}

/** The link to share for an invite: the server's page for it. */
export function inviteLinkUrl(serverUrl: string, code: string): string {
  return `${serverUrl}/invite/${encodeURIComponent(code)}`;
}

/** Reads hollow://invite?server=…&code=…; anything else is null. */
export function parseInviteLink(url: string): InviteLink | null {
  let parsed: URL;
  try {
    parsed = new URL(url);
  } catch {
    return null;
  }
  // Webviews disagree on whether "invite" is the host or the path of a custom scheme.
  const target = parsed.host || parsed.pathname.replace(/^\/+|\/+$/g, "");
  if (parsed.protocol !== "hollow:" || target !== "invite") return null;

  const server = normalizeServerUrl(parsed.searchParams.get("server") ?? "");
  const code = (parsed.searchParams.get("code") ?? "").trim();
  if (!/^https?:\/\/[^/]/i.test(server) || !code || code.length > 64) return null;
  return { server, code };
}

class InviteLinks {
  /** A link that arrived and isn't dealt with yet. The root layout decides what to do with it. */
  pending: InviteLink | null = $state(null);
  /** The code for the register form, until it takes it. */
  #code: string | null = $state(null);

  /** Listens for links, including the one Hollow was started with. Only in Tauri. */
  async start() {
    if (!isTauri()) return;
    const receive = (urls: string[] | null) => {
      for (const url of urls ?? []) {
        const invite = parseInviteLink(url);
        if (invite) this.pending = invite;
      }
    };
    try {
      await onOpenUrl(receive);
      receive(await getCurrent());
    } catch (e) {
      console.warn("[invites] can't receive invite links", e);
    }
  }

  dismiss() {
    this.pending = null;
  }

  /** Switches to the invite's server, signing out of the current one, and opens the register form with the code. */
  async accept() {
    const invite = this.pending;
    if (!invite) return;
    this.pending = null;
    if (session.status !== "signedOut") await session.logout();
    saveSettings({ serverUrl: invite.server });
    this.#code = invite.code;
    // A saved session for that server may exist from earlier, as on the server screen.
    await session.restore();
    if (session.status === "signedOut") await goto("/register");
    else this.#code = null;
  }

  /** The code from the last accepted link, once. Reactive, so an open register form sees a new one. */
  takeCode(): string | null {
    const code = this.#code;
    if (code) this.#code = null;
    return code;
  }
}

export const inviteLinks = new InviteLinks();
