import { useAuth } from "@app/providers/AuthProvider";
import { ACCESS_TYPE_CODES } from "@shared/coretrack/lib/accessTypes";
import { useIsPreviewing } from "@shared/coretrack/lib/preview";

/**
 * Mirrors the server's BR-ACC-001 rule: a caller is read-only only when EVERY effective access
 * type they hold is read-only, and HR_PERSONNEL is the one read-only type. An empty set is not
 * read-only (it has nothing to write with anyway). Pure, so it can be reasoned about on its own.
 */
export function isAllReadOnly(accessTypes: readonly string[]): boolean {
  return accessTypes.length > 0 && accessTypes.every((code) => code === ACCESS_TYPE_CODES.HrPersonnel);
}

/**
 * True when the current view must offer no writes: during an Admin role preview (client choice or
 * server-confirmed), or when every effective type is HR_PERSONNEL (HR view-only). The header's mode
 * bar, RowActionsMenu and SignatureDialog default to it, so a page cannot forget HR view-only by
 * leaving out a `readOnly` prop. UI only: the server still refuses the write (409 / 403).
 */
export function useIsReadOnlyView(): boolean {
  const previewing = useIsPreviewing();
  const { accessTypes, preview } = useAuth();
  return previewing || preview !== null || isAllReadOnly(accessTypes);
}
