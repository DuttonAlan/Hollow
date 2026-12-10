// Signs a LiveKit access token in the client. ONLY for testing against a dev LiveKit server
// (`livekit-server --dev` uses key "devkey" / secret "secret"). Real tokens come from the server (#32).

const base64url = (bytes: Uint8Array) =>
  btoa(String.fromCharCode(...bytes)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");

const encodeJson = (value: unknown) => base64url(new TextEncoder().encode(JSON.stringify(value)));

export async function createDevToken(opts: {
  apiKey: string;
  apiSecret: string;
  room: string;
  identity: string;
  ttlSeconds?: number;
}): Promise<string> {
  const now = Math.floor(Date.now() / 1000);
  const header = encodeJson({ alg: "HS256", typ: "JWT" });
  const payload = encodeJson({
    iss: opts.apiKey,
    sub: opts.identity,
    name: opts.identity,
    nbf: now,
    exp: now + (opts.ttlSeconds ?? 6 * 60 * 60),
    video: { room: opts.room, roomJoin: true, canPublish: true, canSubscribe: true, canPublishData: true },
  });

  const key = await crypto.subtle.importKey(
    "raw",
    new TextEncoder().encode(opts.apiSecret),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"],
  );
  const signature = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(`${header}.${payload}`));
  return `${header}.${payload}.${base64url(new Uint8Array(signature))}`;
}
