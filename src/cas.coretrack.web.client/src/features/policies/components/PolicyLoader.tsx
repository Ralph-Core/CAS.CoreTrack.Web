import type { ReactNode } from "react";
import type { UseQueryResult } from "@tanstack/react-query";
import type { ApiError } from "@shared/api/httpClient";
import { Skeleton } from "@shared/components/ui/skeleton";
import { RecordBoundary, RecordNotFound } from "@shared/coretrack/components/RecordBoundary";
import { LoadError } from "@features/scorecards/components/LoadError";

interface PolicyLoaderProps<T> {
  /** The route's id, parsed; `null` = not a record id. */
  id: number | null;
  query: UseQueryResult<T, ApiError>;
  /** For the loading and error text, e.g. "the document summary". */
  what: string;
  children: (data: T) => ReactNode;
}

/**
 * A policy page's load states: a bad id or a 404 (missing, deleted or out of reach, BR-POL-001 / ADR 0006) shows the
 * not-found page; other failures show the reason and a retry.
 */
export function PolicyLoader<T>({ id, query, what, children }: PolicyLoaderProps<T>) {
  if (id === null) return <RecordNotFound />;
  return (
    <RecordBoundary error={query.error}>
      {query.isLoading ? (
        <div className="space-y-4" aria-busy="true" aria-label={`Loading ${what}`}>
          <Skeleton className="h-32 w-full rounded-xl" />
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      ) : query.isError && !query.data ? (
        <LoadError error={query.error} what={what} onRetry={() => void query.refetch()} />
      ) : query.data ? (
        children(query.data)
      ) : null}
    </RecordBoundary>
  );
}
