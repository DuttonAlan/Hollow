// Client for the server's WebSocket gateway. See docs/reference/protocol.md.
// Reconnects with backoff while started; each connection authenticates with a fresh access token.

export interface Envelope<T = unknown> {
  type: string;
  data?: T;
}

interface HelloData {
  connectionId: string;
  heartbeatIntervalMs: number;
}

export type GatewayStatus = "disconnected" | "connecting" | "connected" | "error";

type Handler = (data: never) => void;

const RETRY_DELAYS_MS = [1_000, 2_000, 5_000, 10_000, 30_000];
/** Delays vary by up to this share, so clients don't all come back at once after the server restarts. */
const RETRY_JITTER = 0.25;
/** From opening the socket until `ready`. */
const CONNECT_TIMEOUT_MS = 15_000;
const PONG_TIMEOUT_MS = 10_000;

export class GatewayClient {
  status: GatewayStatus = $state("disconnected");
  connectionId: string | null = $state(null);
  /** Round-trip time of the last ping, in ms. */
  latencyMs: number | null = $state(null);

  #url = "";
  #getToken: (() => Promise<string>) | null = null;
  #socket: WebSocket | null = null;
  #heartbeat: ReturnType<typeof setInterval> | null = null;
  #retry: ReturnType<typeof setTimeout> | null = null;
  /** Failed attempts since the last `ready`. */
  #attempt = 0;
  /** Runs while waiting for `ready` or a `pong`. The connection counts as dead when it ends. */
  #deadline: ReturnType<typeof setTimeout> | null = null;
  #handlers = new Map<string, Set<Handler>>();

  constructor() {
    // The network is back, or the user is, maybe after the computer slept: don't wait to find out.
    window.addEventListener("online", () => this.#wake());
    window.addEventListener("focus", () => this.#wake());
  }

  /** Connects and keeps the connection up until `stop`. */
  start(url: string, getToken: () => Promise<string>) {
    this.stop();
    this.#url = url;
    this.#getToken = getToken;
    void this.#open();
  }

  stop() {
    this.#getToken = null;
    if (this.#retry) clearTimeout(this.#retry);
    this.#retry = null;
    this.#attempt = 0;
    this.#close();
    this.status = "disconnected";
  }

  /** Calls `handler` for every event of this type. Returns a function that unsubscribes. */
  on<T>(type: string, handler: (data: T) => void): () => void {
    let set = this.#handlers.get(type);
    if (!set) this.#handlers.set(type, (set = new Set()));
    set.add(handler as Handler);
    return () => set.delete(handler as Handler);
  }

  send<T>(type: string, data?: T) {
    if (this.#socket?.readyState === WebSocket.OPEN) {
      this.#socket.send(JSON.stringify({ type, data } satisfies Envelope<T>));
    }
  }

  async #open() {
    const getToken = this.#getToken;
    if (!getToken) return;
    this.status = this.#attempt > 2 ? "error" : "connecting";

    let token: string;
    try {
      token = await getToken();
    } catch {
      if (this.#getToken === getToken) this.#scheduleRetry();
      return;
    }
    if (this.#getToken !== getToken) return; // stopped or restarted meanwhile

    const socket = new WebSocket(`${this.#url}?access_token=${encodeURIComponent(token)}`);
    this.#socket = socket;
    this.#startDeadline(CONNECT_TIMEOUT_MS);

    socket.onmessage = (e) => {
      if (this.#socket === socket) this.#handle(JSON.parse(e.data as string) as Envelope);
    };
    socket.onclose = () => {
      if (this.#socket === socket) this.#reconnect();
    };
  }

  #reconnect() {
    this.#close();
    this.#scheduleRetry();
  }

  /** Retries now if a retry is pending, and otherwise checks that the connection still works. */
  #wake() {
    if (this.#retry) {
      clearTimeout(this.#retry);
      this.#retry = null;
      void this.#open();
    } else if (this.status === "connected") {
      this.#ping();
    }
  }

  #close() {
    this.#stopHeartbeat();
    const socket = this.#socket;
    this.#socket = null;
    socket?.close();
    this.connectionId = null;
    this.latencyMs = null;
  }

  #scheduleRetry() {
    if (!this.#getToken) return;
    const delay = RETRY_DELAYS_MS[Math.min(this.#attempt, RETRY_DELAYS_MS.length - 1)];
    const jitter = 1 + RETRY_JITTER * (2 * Math.random() - 1);
    this.#attempt++;
    this.status = this.#attempt > 2 ? "error" : "connecting";
    this.#retry = setTimeout(() => {
      this.#retry = null;
      void this.#open();
    }, delay * jitter);
  }

  #handle(msg: Envelope) {
    switch (msg.type) {
      case "hello": {
        const hello = msg.data as HelloData;
        this.connectionId = hello.connectionId;
        this.#heartbeat = setInterval(() => this.#ping(), hello.heartbeatIntervalMs);
        break;
      }
      case "ready":
        this.status = "connected";
        this.#attempt = 0;
        this.#clearDeadline();
        this.#ping();
        break;
      case "pong": {
        this.#clearDeadline();
        const sentAt = (msg.data as { sentAt?: number } | undefined)?.sentAt;
        if (typeof sentAt === "number") this.latencyMs = Math.round(performance.now() - sentAt);
        break;
      }
      case "error":
        console.warn("[gateway] error", msg.data);
        break;
    }

    for (const handler of this.#handlers.get(msg.type) ?? []) handler(msg.data as never);
  }

  #ping() {
    // Still waiting for an answer.
    if (this.#deadline) return;
    this.#startDeadline(PONG_TIMEOUT_MS);
    this.send("ping", { sentAt: performance.now() });
  }

  #startDeadline(ms: number) {
    this.#clearDeadline();
    this.#deadline = setTimeout(() => this.#reconnect(), ms);
  }

  #clearDeadline() {
    if (this.#deadline) clearTimeout(this.#deadline);
    this.#deadline = null;
  }

  #stopHeartbeat() {
    if (this.#heartbeat) clearInterval(this.#heartbeat);
    this.#heartbeat = null;
    this.#clearDeadline();
  }
}

export const gateway = new GatewayClient();
