import { ApiError } from "@shared/api/httpClient";

/**
 * True when an error is the server's 404 (ADR 0006, BR-ACC-005). The server answers 404 for
 * BOTH a missing record and one outside the caller's scope, so the client cannot and must
 * not tell them apart.
 */
export function isNotFound(error: unknown): boolean {
  return error instanceof ApiError && error.status === 404;
}

/**
 * The text to show for a failed call: the first field message of a 400 (e.g. the signature
 * rules), else the server's message (e.g. the 409 "You can keep at most 3 saved signatures…"),
 * else `fallback`.
 */
export function apiErrorMessage(error: unknown, fallback: string): string {
  if (error instanceof ApiError) {
    const first = Object.values(error.errors ?? {}).find((messages) => messages.length > 0)?.[0];
    return first ?? (error.message || fallback);
  }
  return error instanceof Error && error.message ? error.message : fallback;
}
