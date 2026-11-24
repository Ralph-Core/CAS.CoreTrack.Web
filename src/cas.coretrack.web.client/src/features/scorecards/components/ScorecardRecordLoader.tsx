import type { ReactNode } from "react";
import { useParams } from "react-router-dom";
import NotFoundPage from "@app/pages/NotFoundPage";
import { Skeleton } from "@shared/components/ui/skeleton";
import { RecordBoundary } from "@shared/coretrack/components/RecordBoundary";
import { LoadError } from "@features/scorecards/components/LoadError";
import { parseRecordId } from "@features/scorecards/lib/recordView";
import { scorecardQueries } from "@features/scorecards/queries";
import type { ScorecardDetailDto } from "@features/scorecards/types";

/**
 * Loads the scorecard named by the route's `:id` (GET /{id}) and renders `children` with it. A bad
 * id or a 404 (missing OR out of scope, ADR 0006) shows the not-found page; other failures show
 * the reason and a retry.
 */
export function ScorecardRecordLoader({ children }: { children: (record: ScorecardDetailDto) => ReactNode }) {
  const id = parseRecordId(useParams().id);
  const query = scorecardQueries.useDetail(id ?? undefined);

  if (id === null) return <NotFoundPage embedded />;

  return (
    <RecordBoundary error={query.error}>
      {query.isLoading ? (
        <div className="space-y-4" aria-busy="true" aria-label="Loading the scorecard">
          <Skeleton className="h-32 w-full rounded-xl" />
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      ) : query.isError ? (
        <LoadError error={query.error} what="the scorecard" onRetry={() => void query.refetch()} />
      ) : query.data ? (
        children(query.data)
      ) : null}
    </RecordBoundary>
  );
}
