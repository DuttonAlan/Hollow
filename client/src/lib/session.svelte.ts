// The signed-in account. The access token stays in memory; the refresh token is kept in the OS credential
// store per server, so the app stays signed in across restarts. Access tokens are refreshed when needed.
import {
  ApiError,
  NetworkError,
  request,
  requestBlob,
  upload,
  type RequestOptions,
  type UploadOptions,
} from "#lib/api.ts";
import { deleteSecret, getSecret, setSecret } from "#lib/secrets.ts";
import { settings } from "#lib/settings.svelte.ts";
import type { AuthResponse, CurrentUser } from "#lib/types.ts";

/** `unreachable`: a saved session exists, but the server could not be reached to resume it. */
export type SessionStatus = "loading" | "signedOut" | "signedIn" | "unreachable";

export interface Registration {
  username: string;
  displayName: string;
  password: string;
  inviteCode: string;
}

/** Refresh a little early, so a token never expires on its way to the server. */
const EXPIRY_MARGIN_MS = 60_000;

const refreshTokenKey = () => `refresh-token:${settings.serverUrl}`;

class Session {
  status: SessionStatus = $state("loading");
  user: CurrentUser | null = $state(null);

  #accessToken: string | null = null;
  #expiresAt = 0;
  #refreshToken: string | null = null;
  #refreshing: Promise<void> | null = null;

  /** Resumes the saved session for the current server, if there is one. */
  async restore() {
    this.status = "loading";
    this.#refreshToken = await getSecret(refreshTokenKey()).catch((e: unknown) => {
      console.warn("[session] could not read the saved session", e);
      return null;
    });
    if (!this.#refreshToken) {
      this.status = "signedOut";
      return;
    }

    try {
      await this.#refresh();
    } catch (e) {
      if (e instanceof NetworkError) this.status = "unreachable";
    }
  }

  async login(username: string, password: string) {
    this.#accept(await request<AuthResponse>(settings.serverUrl, "/auth/login", { method: "POST", body: { username, password } }));
  }

  async register(registration: Registration) {
    this.#accept(await request<AuthResponse>(settings.serverUrl, "/auth/register", { method: "POST", body: registration }));
  }

  /** Sets a new password. The server ends every session, so this one continues with the new tokens it gets. */
  async changePassword(currentPassword: string, newPassword: string) {
    this.#accept(
      await this.api<AuthResponse>("/auth/password", { method: "POST", body: { currentPassword, newPassword } }),
    );
  }

  async logout() {
    const refreshToken = this.#refreshToken;
    const serverUrl = settings.serverUrl;
    await this.#clear();
    if (refreshToken) {
      // Best effort: the session is gone locally either way.
      request(serverUrl, "/auth/logout", { method: "POST", body: { refreshToken } }).catch(() => {});
    }
  }

  /** A valid access token, refreshed first if it is about to expire. Throws ApiError 401 when signed out. */
  async accessToken(): Promise<string> {
    if (!this.#accessToken || Date.now() > this.#expiresAt - EXPIRY_MARGIN_MS) await this.#refresh();
    return this.#accessToken!;
  }

  /** An authenticated call to the server. */
  api<T>(path: string, options: RequestOptions = {}): Promise<T> {
    return this.#authenticated((token) => request<T>(settings.serverUrl, path, { ...options, token }));
  }

  /** Downloads a file into memory. */
  blob(path: string): Promise<Blob> {
    return this.#authenticated((token) => requestBlob(settings.serverUrl, path, token));
  }

  upload<T>(path: string, file: File, options: UploadOptions = {}): Promise<T> {
    return this.#authenticated((token) => upload<T>(settings.serverUrl, path, file, { ...options, token }));
  }

  /** If the server rejects the token, refreshes it once and retries. */
  async #authenticated<T>(call: (token: string) => Promise<T>): Promise<T> {
    try {
      return await call(await this.accessToken());
    } catch (e) {
      if (!(e instanceof ApiError && e.status === 401)) throw e;
      this.#expiresAt = 0;
      return call(await this.accessToken());
    }
  }

  /** Exchanges the refresh token for a new pair. Concurrent callers share one request, as each token works once. */
  #refresh(): Promise<void> {
    this.#refreshing ??= (async () => {
      try {
        if (!this.#refreshToken) throw new ApiError(401, "Signed out.");
        const response = await request<AuthResponse>(settings.serverUrl, "/auth/refresh", {
          method: "POST",
          body: { refreshToken: this.#refreshToken },
        });
        this.#accept(response);
      } catch (e) {
        if (e instanceof ApiError && e.status === 401) await this.#clear();
        throw e;
      } finally {
        this.#refreshing = null;
      }
    })();
    return this.#refreshing;
  }

  #accept(response: AuthResponse) {
    this.#accessToken = response.accessToken;
    this.#expiresAt = Date.parse(response.accessTokenExpiresAt);
    this.#refreshToken = response.refreshToken;
    this.user = response.user;
    this.status = "signedIn";
    setSecret(refreshTokenKey(), response.refreshToken).catch((e: unknown) =>
      console.warn("[session] could not save the session; you will need to sign in again next time", e),
    );
  }

  async #clear() {
    this.#accessToken = null;
    this.#expiresAt = 0;
    this.#refreshToken = null;
    this.user = null;
    this.status = "signedOut";
    await deleteSecret(refreshTokenKey()).catch(() => {});
  }
}

export const session = new Session();
