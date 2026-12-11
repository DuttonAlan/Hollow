// Running calls in all conversations and which of them are ringing, kept up to date by the gateway.
// The call this client is in is `voice`.
import { chat } from "#lib/chat.svelte.ts";
import { gateway } from "#lib/gateway.svelte.ts";
import { session } from "#lib/session.svelte.ts";
import type { Call, CallEndedData, CallParticipantData, MemberRemovedData, ReadyData } from "#lib/types.ts";

const RING_TIMEOUT_MS = 30_000;

interface Ringing {
  call: Call;
  timeout: ReturnType<typeof setTimeout>;
}

class Calls {
  /** By conversation ID. */
  #running: Record<string, Call> = $state({});
  /** The one that started ringing first comes first. */
  #ringing: Ringing[] = $state.raw([]);

  constructor() {
    gateway.on<ReadyData>("ready", (data) => this.#onReady(data));
    gateway.on<Call>("call.started", (call) => this.#onStarted(call));
    gateway.on<CallParticipantData>("call.participant_joined", (data) => this.#onParticipantsChanged(data));
    gateway.on<CallParticipantData>("call.participant_left", (data) => this.#onParticipantsChanged(data));
    gateway.on<Call>("call.updated", (call) => {
      if (this.#running[call.conversationId]?.id === call.id) this.#running[call.conversationId] = call;
    });
    gateway.on<CallEndedData>("call.ended", (data) => this.#onEnded(data));
    gateway.on<MemberRemovedData>("member.removed", ({ conversationId, userId }) => {
      if (userId === session.user?.id) this.#remove(conversationId);
    });
  }

  get(conversationId: string): Call | undefined {
    return this.#running[conversationId];
  }

  /** All running calls the user can see, longest running first. */
  get all(): Call[] {
    return Object.values(this.#running).sort((a, b) => Date.parse(a.startedAt) - Date.parse(b.startedAt));
  }

  /** The call the user is in, among those this client knows of. */
  of(userId: string): Call | undefined {
    return Object.values(this.#running).find((call) => call.participantIds.includes(userId));
  }

  /** Calls that others started and that the user hasn't answered yet. None ring while the user is in Do not disturb. */
  get ringing(): Call[] {
    if (session.user?.availability === "doNotDisturb") return [];
    return this.#ringing.map((r) => r.call);
  }

  /** The user answered or declined, or the call rang long enough. */
  stopRinging(conversationId: string) {
    for (const r of this.#ringing) {
      if (r.call.conversationId === conversationId) clearTimeout(r.timeout);
    }
    this.#ringing = this.#ringing.filter((r) => r.call.conversationId !== conversationId);
  }

  reset() {
    for (const { timeout } of this.#ringing) clearTimeout(timeout);
    this.#ringing = [];
    this.#running = {};
  }

  /** Calls found here may have been running for a while, so they don't start to ring. */
  #onReady({ calls }: ReadyData) {
    this.#running = Object.fromEntries(calls.map((call) => [call.conversationId, call]));
    for (const { call: { conversationId, id } } of this.#ringing) {
      const call = this.#running[conversationId];
      if (call?.id !== id || this.#isIn(call)) this.stopRinging(conversationId);
    }
  }

  #onStarted(call: Call) {
    this.#running[call.conversationId] = call;
    this.stopRinging(call.conversationId);
    const doNotDisturb = session.user?.availability === "doNotDisturb";
    if (call.startedBy === session.user?.id || this.#isIn(call) || chat.get(call.conversationId)?.isMuted || doNotDisturb) {
      return;
    }
    const timeout = setTimeout(() => this.stopRinging(call.conversationId), RING_TIMEOUT_MS);
    this.#ringing = [...this.#ringing, { call, timeout }];
  }

  #onParticipantsChanged({ call }: CallParticipantData) {
    this.#running[call.conversationId] = call;
    // Answered on another device of the user.
    if (this.#isIn(call)) this.stopRinging(call.conversationId);
  }

  #onEnded({ id, conversationId }: CallEndedData) {
    if (this.#running[conversationId]?.id === id) this.#remove(conversationId);
  }

  #remove(conversationId: string) {
    delete this.#running[conversationId];
    this.stopRinging(conversationId);
  }

  #isIn(call: Call): boolean {
    return !!session.user && call.participantIds.includes(session.user.id);
  }
}

export const calls = new Calls();
