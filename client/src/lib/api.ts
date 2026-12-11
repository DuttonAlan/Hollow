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
  method?: "GET" | "POST" | "PUT" | "PATCH" | "DELETE";
  body?: unknown;
  token?: string;
}

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

export async function request<T>(serverUrl: string, path: string, options: RequestOptions = {}): Promise<T> {
  const res = await send(serverUrl, path, options, 15_000);
  if (res.status === 204) return undefined as T;
  try {
    return (await res.json()) as T;
  } catch {
    throw new NetworkError(`The connection to ${serverUrl} was interrupted.`);
  }
}

/** Downloads a file into memory. */
export async function requestBlob(serverUrl: string, path: string, token: string): Promise<Blob> {
  const res = await send(serverUrl, path, { token }, 120_000);
  try {
    return await res.blob();
  } catch {
    throw new NetworkError(`The connection to ${serverUrl} was interrupted.`);
  }
}

export interface UploadOptions {
  token?: string;
  method?: "POST" | "PUT";
  /** More form fields to send with the file. */
  fields?: Record<string, string>;
  /** Called with the share sent so far, from 0 to 1. */
  onprogress?: (progress: number) => void;
  signal?: AbortSignal;
}

/** Uploads a file as multipart form data. Uses XMLHttpRequest, as `fetch` doesn't report upload progress. */
export function upload<T>(serverUrl: string, path: string, file: File, options: UploadOptions = {}): Promise<T> {
  return new Promise((resolve, reject) => {
    const form = new FormData();
    form.append("file", file, file.name);
    for (const [name, value] of Object.entries(options.fields ?? {})) form.append(name, value);

    const xhr = new XMLHttpRequest();
    xhr.open(options.method ?? "POST", serverUrl + path);
    if (options.token) xhr.setRequestHeader("Authorization", `Bearer ${options.token}`);
    xhr.upload.onprogress = (e) => {
      if (e.lengthComputable) options.onprogress?.(e.loaded / e.total);
    };
    xhr.onload = () => {
      if (xhr.status >= 200 && xhr.status < 300) resolve(JSON.parse(xhr.responseText) as T);
      else reject(toApiError(xhr.status, xhr.responseText));
    };
    xhr.onerror = () => reject(new NetworkError(`Can't reach ${serverUrl}.`));
    xhr.onabort = () => reject(new DOMException("The upload was cancelled.", "AbortError"));

    if (options.signal?.aborted) return xhr.onabort(new ProgressEvent("abort"));
    options.signal?.addEventListener("abort", () => xhr.abort(), { once: true });
    xhr.send(form);
  });
}

async function send(serverUrl: string, path: string, options: RequestOptions, timeoutMs: number): Promise<Response> {
  const headers: Record<string, string> = {};
  if (options.body !== undefined) headers["Content-Type"] = "application/json";
  if (options.token) headers.Authorization = `Bearer ${options.token}`;

  let res: Response;
  try {
    res = await fetch(serverUrl + path, {
      method: options.method ?? "GET",
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: AbortSignal.timeout(timeoutMs),
    });
  } catch {
    throw new NetworkError(`Can't reach ${serverUrl}.`);
  }

  if (res.ok) return res;
  throw toApiError(res.status, await res.text().catch(() => ""));
}

function toApiError(status: number, body: string): ApiError {
  let problem: ProblemDetails = {};
  try {
    problem = JSON.parse(body) as ProblemDetails;
  } catch {
    // No JSON body, e.g. 429 from the rate limiter or 413 from a reverse proxy.
  }
  let message = problem.detail ?? problem.title ?? `The server answered with HTTP ${status}.`;
  if (status === 429) message = "Too many attempts. Wait a minute and try again.";
  if (status === 413) message = "This file is too large.";
  return new ApiError(status, message, problem.errors ?? {});
}

export function errorMessage(e: unknown): string {
  return e instanceof Error ? e.message : String(e);
}
