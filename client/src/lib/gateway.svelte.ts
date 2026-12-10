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
  #attempt = 0;
  #awaitingPong = false;
  #handlers = new Map<string, Set<Handler>>();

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

    socket.onmessage = (e) => this.#handle(JSON.parse(e.data as string) as Envelope);
    socket.onclose = () => {
      if (this.#socket !== socket) return;
      this.#close();
      this.#scheduleRetry();
    };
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
    this.#attempt++;
    this.status = this.#attempt > 2 ? "error" : "connecting";
    this.#retry = setTimeout(() => void this.#open(), delay);
  }

  #handle(msg: Envelope) {
    switch (msg.type) {
      case "hello": {
        const hello = msg.data as HelloData;
        this.status = "connected";
        this.#attempt = 0;
        this.connectionId = hello.connectionId;
        this.#startHeartbeat(hello.heartbeatIntervalMs);
        break;
      }
      case "pong": {
        this.#awaitingPong = false;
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

  #startHeartbeat(intervalMs: number) {
    this.#stopHeartbeat();
    const ping = () => {
      // No pong since the last ping: the connection is dead even if the socket hasn't noticed.
      if (this.#awaitingPong) {
        this.#close();
        this.#scheduleRetry();
        return;
      }
      this.#awaitingPong = true;
      this.send("ping", { sentAt: performance.now() });
    };
    ping();
    this.#heartbeat = setInterval(ping, intervalMs);
  }

  #stopHeartbeat() {
    if (this.#heartbeat) clearInterval(this.#heartbeat);
    this.#heartbeat = null;
    this.#awaitingPong = false;
  }
}

export const gateway = new GatewayClient();
