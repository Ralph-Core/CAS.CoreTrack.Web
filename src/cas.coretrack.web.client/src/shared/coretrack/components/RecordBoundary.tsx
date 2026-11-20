import type { ReactNode } from "react";
import NotFoundPage from "@app/pages/NotFoundPage";
import { isNotFound } from "@shared/coretrack/lib/recordErrors";

/**
 * The one way a record page turns an API 404 into the NotFound page, inside the shell.
 * Never show "forbidden" for a record: a missing and an out-of-scope record look the same.
 * A 403 from a missing `[HasPermission]` is a page-level matter and keeps its existing
 * handling (PermissionGuard / Unauthorized); this only intercepts 404.
 *
 * @example
 * const q = useQuery(recordQueries.detail(id));
 * return (
 *   <RecordBoundary error={q.error}>
 *     {q.data && <RecordView record={q.data} />}
 *   </RecordBoundary>
 * );
 *
 * Other errors are left to the caller's normal error state: render children as usual.
 */
export function RecordBoundary({ error, children }: { error: unknown; children: ReactNode }) {
  if (isNotFound(error)) return <NotFoundPage embedded />;
  return <>{children}</>;
}
