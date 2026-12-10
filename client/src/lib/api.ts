// Plain HTTP calls to the server. Authenticated calls go through `session.api`, which adds the access token.

/** The server answered with an error. `fieldErrors` holds validation messages keyed by request field. */
export class ApiError extends Error {
  readonly status: number;
  readonly fieldErrors: Record<string, string[]>;

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message);
    this.status = status;
    this.fieldErrors = fieldErrors;
  }

  field(name: string): string | undefined {
    return this.fieldErrors[name]?.[0];
  }
}

/** The server could not be reached at all. */
export class NetworkError extends Error {}

export interface RequestOptions {
  method?: "GET" | "POST" | "PATCH" | "DELETE";
  body?: unknown;
  token?: string;
}

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

export async function request<T>(serverUrl: string, path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = {};
  if (options.body !== undefined) headers["Content-Type"] = "application/json";
  if (options.token) headers.Authorization = `Bearer ${options.token}`;

  let res: Response;
  try {
    res = await fetch(serverUrl + path, {
      method: options.method ?? "GET",
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: AbortSignal.timeout(15_000),
    });
  } catch {
    throw new NetworkError(`Can't reach ${serverUrl}.`);
  }

  if (res.ok) return (res.status === 204 ? undefined : await res.json()) as T;

  let problem: ProblemDetails = {};
  try {
    problem = (await res.json()) as ProblemDetails;
  } catch {
    // No JSON body, e.g. 429 from the rate limiter.
  }
  const message =
    res.status === 429
      ? "Too many attempts. Wait a minute and try again."
      : (problem.detail ?? problem.title ?? `The server answered with HTTP ${res.status}.`);
  throw new ApiError(res.status, message, problem.errors ?? {});
}

export function errorMessage(e: unknown): string {
  return e instanceof Error ? e.message : String(e);
}
