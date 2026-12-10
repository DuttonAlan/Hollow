// Minimal client for the server's WebSocket gateway. See docs/protocol.md.
// Reconnect handling is tracked in #43.

export interface Envelope<T = unknown> {
  type: string;
  data?: T;
}

interface HelloData {
  connectionId: string;
  heartbeatIntervalMs: number;
}

export type GatewayStatus = "disconnected" | "connecting" | "connected" | "error";

export class GatewayClient {
  status: GatewayStatus = $state("disconnected");
  connectionId: string | null = $state(null);
  /** Round-trip time of the last ping, in ms. */
  latencyMs: number | null = $state(null);

  #socket: WebSocket | null = null;
  #heartbeat: ReturnType<typeof setInterval> | null = null;

  connect(url: string) {
    this.disconnect();
    this.status = "connecting";

    const socket = new WebSocket(url);
    this.#socket = socket;

    socket.onmessage = (e) => this.#handle(JSON.parse(e.data) as Envelope);
    socket.onerror = () => {
      if (this.#socket === socket) this.status = "error";
    };
    socket.onclose = () => {
      if (this.#socket !== socket) return;
      this.#stopHeartbeat();
      if (this.status !== "error") this.status = "disconnected";
      this.connectionId = null;
    };
  }

  disconnect() {
    this.#stopHeartbeat();
    const socket = this.#socket;
    this.#socket = null;
    socket?.close();
    this.status = "disconnected";
    this.connectionId = null;
    this.latencyMs = null;
  }

  send<T>(type: string, data?: T) {
    if (this.#socket?.readyState === WebSocket.OPEN) {
      this.#socket.send(JSON.stringify({ type, data } satisfies Envelope<T>));
    }
  }

  #handle(msg: Envelope) {
    switch (msg.type) {
      case "hello": {
        const hello = msg.data as HelloData;
        this.status = "connected";
        this.connectionId = hello.connectionId;
        this.#startHeartbeat(hello.heartbeatIntervalMs);
        break;
      }
      case "pong": {
        const sentAt = (msg.data as { sentAt?: number } | undefined)?.sentAt;
        if (typeof sentAt === "number") this.latencyMs = Math.round(performance.now() - sentAt);
        break;
      }
      case "error":
        console.warn("[gateway] error", msg.data);
        break;
    }
  }

  #startHeartbeat(intervalMs: number) {
    this.#stopHeartbeat();
    const ping = () => this.send("ping", { sentAt: performance.now() });
    ping();
    this.#heartbeat = setInterval(ping, intervalMs);
  }

  #stopHeartbeat() {
    if (this.#heartbeat) clearInterval(this.#heartbeat);
    this.#heartbeat = null;
  }
}

export const gateway = new GatewayClient();
