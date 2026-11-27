import type { ReactNode } from "react";
import { useParams } from "react-router-dom";
import { Skeleton } from "@shared/components/ui/skeleton";
import { RecordBoundary, RecordNotFound } from "@shared/coretrack/components/RecordBoundary";
import { LoadError } from "@features/scorecards/components/LoadError";
import { parseRecordId } from "@features/scorecards/lib/recordView";
import { pipQueries } from "@features/pips/queries";
import type { PipDetailDto } from "@features/pips/types";

/**
 * Loads the PIP named by the route's `:id` (GET /{id}) and renders `children` with it. A bad id or a 404 (missing
 * OR out of scope, ADR 0006) shows the not-found page; other failures show the reason and a retry.
 */
export function PipRecordLoader({ children }: { children: (record: PipDetailDto) => ReactNode }) {
  const id = parseRecordId(useParams().id);
  const query = pipQueries.useDetail(id ?? undefined);

  if (id === null) return <RecordNotFound />;

  return (
    <RecordBoundary error={query.error}>
      {query.isLoading ? (
        <div className="space-y-4" aria-busy="true" aria-label="Loading the PIP">
          <Skeleton className="h-32 w-full rounded-xl" />
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      ) : query.isError ? (
        <LoadError error={query.error} what="the PIP" onRetry={() => void query.refetch()} />
      ) : query.data ? (
        children(query.data)
      ) : null}
    </RecordBoundary>
  );
}
