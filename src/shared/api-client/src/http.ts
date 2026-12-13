// src/shared/api-client/src/http.ts
// The one place a request leaves either app: adds the API address and the signed-in user's token.
// Each app calls configureApi once at start-up. A refused rule (HTTP 422) carries a code the app turns into a sentence.

type Config = { baseUrl: string; getToken: () => Promise<string | null> | string | null };

let config: Config = { baseUrl: "", getToken: () => null };

export function configureApi(next: Config): void {
  config = next;
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    /** The rule's code for a 422, for example "SameRegime"; undefined otherwise. */
    readonly code: string | undefined,
    readonly body: unknown,
  ) {
    super(`API answered ${status}${code ? ` (${code})` : ""}`);
  }
}

export async function http<T>(url: string, init?: RequestInit): Promise<T> {
  const token = await config.getToken();
  const headers = new Headers(init?.headers);
  if (token) headers.set("Authorization", `Bearer ${token}`);
  const response = await fetch(config.baseUrl + url, { ...init, headers });
  const text = await response.text();
  const data: unknown = text ? JSON.parse(text) : undefined;
  if (!response.ok) {
    const code = typeof data === "object" && data !== null && "code" in data ? String((data as { code: unknown }).code) : undefined;
    throw new ApiError(response.status, code, data);
  }
  return { data, status: response.status, headers: response.headers } as T;
}
