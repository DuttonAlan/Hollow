// Files picked for a message. They upload right away, so sending only passes on their IDs, and are kept per
// conversation, so switching to another one doesn't stop them.
import { ApiError } from "#lib/api.ts";
import { chat } from "#lib/chat.svelte.ts";
import { formatBytes } from "#lib/format.ts";
import { session } from "#lib/session.svelte.ts";
import type { Attachment } from "#lib/types.ts";

export interface Upload {
  id: string;
  file: File;
  /** For formats every webview can show; freed when the upload leaves the list. */
  previewUrl: string | null;
  status: "waiting" | "uploading" | "done" | "failed";
  /** Share sent so far, from 0 to 1. */
  progress: number;
  error: string | null;
  attachment: Attachment | null;
}

const MAX_PER_MESSAGE = 10;
/** Leaves some of the few connections a webview opens per server to everything else. */
const MAX_PARALLEL = 3;
const PREVIEW_TYPES = ["image/png", "image/jpeg", "image/gif", "image/webp"];

class Uploads {
  #byConversation: Record<string, Upload[]> = $state({});
  #notices: Record<string, string> = $state({});
  #running = new Map<string, AbortController>();

  list(conversationId: string): Upload[] {
    return this.#byConversation[conversationId] ?? [];
  }

  /** Why files weren't added, if some weren't. */
  notice(conversationId: string): string | undefined {
    return this.#notices[conversationId];
  }

  add(conversationId: string, files: File[]) {
    if (files.length === 0) return;
    delete this.#notices[conversationId];
    this.#byConversation[conversationId] ??= [];
    const list = this.#byConversation[conversationId];
    for (const file of files) {
      if (list.length >= MAX_PER_MESSAGE) {
        this.#notices[conversationId] = `A message can have up to ${MAX_PER_MESSAGE} files.`;
        break;
      }
      if (file.size > chat.maxAttachmentBytes) {
        this.#notices[conversationId] = `“${file.name}” is larger than ${formatBytes(chat.maxAttachmentBytes)}.`;
        continue;
      }
      list.push({
        id: crypto.randomUUID(),
        file,
        previewUrl: PREVIEW_TYPES.includes(file.type) ? URL.createObjectURL(file) : null,
        status: "waiting",
        progress: 0,
        error: null,
        attachment: null,
      });
    }
    this.#startNext();
  }

  /** Removes the file from the message and stops its upload. The server deletes files that are never sent. */
  remove(conversationId: string, id: string) {
    const list = this.list(conversationId);
    const i = list.findIndex((u) => u.id === id);
    if (i < 0) return;
    delete this.#notices[conversationId];
    const [upload] = list.splice(i, 1);
    this.#release(upload);
    this.#startNext();
  }

  retry(upload: Upload) {
    upload.status = "waiting";
    upload.error = null;
    this.#startNext();
  }

  /** The uploaded files, which leave the list as they are about to be sent. */
  take(conversationId: string): Attachment[] {
    const list = this.list(conversationId);
    delete this.#byConversation[conversationId];
    delete this.#notices[conversationId];
    for (const upload of list) this.#release(upload);
    return list.flatMap((u) => u.attachment ?? []);
  }

  reset() {
    for (const upload of Object.values(this.#byConversation).flat()) this.#release(upload);
    this.#byConversation = {};
    this.#notices = {};
  }

  #startNext() {
    for (const upload of Object.values(this.#byConversation).flat()) {
      if (this.#running.size >= MAX_PARALLEL) return;
      if (upload.status === "waiting") void this.#start(upload);
    }
  }

  async #start(upload: Upload) {
    const controller = new AbortController();
    this.#running.set(upload.id, controller);
    upload.status = "uploading";
    upload.progress = 0;
    try {
      upload.attachment = await session.upload<Attachment>("/attachments", upload.file, {
        signal: controller.signal,
        onprogress: (progress) => (upload.progress = progress),
      });
      upload.status = "done";
    } catch (e) {
      if (controller.signal.aborted) return;
      console.warn("[uploads] upload failed", e);
      upload.status = "failed";
      upload.error = e instanceof ApiError ? (e.field("file") ?? e.message) : "Upload interrupted.";
    } finally {
      this.#running.delete(upload.id);
      this.#startNext();
    }
  }

  #release(upload: Upload) {
    this.#running.get(upload.id)?.abort();
    this.#running.delete(upload.id);
    if (upload.previewUrl) URL.revokeObjectURL(upload.previewUrl);
  }
}

export const uploads = new Uploads();

/** The files being pasted or dropped, without folders, which can't be uploaded. */
export function filesIn(data: DataTransfer | null): File[] {
  return [...(data?.items ?? [])]
    .filter((item) => item.kind === "file" && !item.webkitGetAsEntry()?.isDirectory)
    .flatMap((item) => item.getAsFile() ?? []);
}
