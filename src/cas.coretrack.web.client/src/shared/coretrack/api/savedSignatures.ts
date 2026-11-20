import { createCrudApi } from "@shared/api/crudFactory";
import { createCrudQueries } from "@shared/api/queryFactory";

/**
 * The caller's reusable signatures (app.EmployeeSavedSignatures), at most 3 active.
 * Server: `SavedSignaturesController` (`api/saved-signatures`) and
 * `Application/Features/SavedSignatures`. Only these three calls exist:
 * - `getAll()`   GET    → mine, newest first   (`savedsignature.view`)
 * - `create()`   POST   → 409 at 3 active, 400 on a bad image (`savedsignature.create`)
 * - `remove(id)` DELETE → soft delete; 404 if not mine (`savedsignature.delete`)
 * There is no update, table, dropdown or by-id endpoint; do not call those.
 */
export interface SavedSignatureDto {
  id: number;
  /** D5 PNG data URL. */
  signature: string;
  /** Server Manila wall-clock time. */
  createdAt: string;
}

export interface CreateSavedSignatureRequest {
  signature: string;
}

/** Exact server permission strings (`[HasPermission]` on SavedSignaturesController). */
export const SAVED_SIGNATURE_PERMISSIONS = {
  view: "savedsignature.view",
  create: "savedsignature.create",
  delete: "savedsignature.delete",
} as const;

/** BR-SIG-003: the server's cap; the 4th save answers 409 with its own message. */
export const MAX_SAVED_SIGNATURES = 3;

export const savedSignaturesApi = createCrudApi<SavedSignatureDto, CreateSavedSignatureRequest, never>(
  "saved-signatures",
);

export const savedSignatureQueries = createCrudQueries<SavedSignatureDto, CreateSavedSignatureRequest, never>(
  "saved-signatures",
  savedSignaturesApi,
);
