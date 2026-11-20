import { ApiError } from "@shared/api/httpClient";

/**
 * True when an error is the server's 404 (ADR 0006, BR-ACC-005). The server answers 404 for
 * BOTH a missing record and one outside the caller's scope, so the client cannot and must
 * not tell them apart.
 */
export function isNotFound(error: unknown): boolean {
  return error instanceof ApiError && error.status === 404;
}
