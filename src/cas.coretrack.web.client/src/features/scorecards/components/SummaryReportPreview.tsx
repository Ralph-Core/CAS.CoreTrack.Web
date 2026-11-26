import { Skeleton } from "@shared/components/ui/skeleton";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { isNotFound } from "@shared/coretrack/lib/recordErrors";
import { LoadError } from "@features/scorecards/components/LoadError";
import { SummaryReportSection } from "@features/scorecards/components/SummaryReportSection";
import type { UseQueryResult } from "@tanstack/react-query";
import type { ApiError } from "@shared/api/httpClient";
import type { ScorecardSummaryReportDto } from "@features/scorecards/types";

/** What the preview needs from an entry hook (Scorecard's and Performance Evaluation's share the shape). */
export interface SummaryReportPreviewEntry {
  /** Null until an employee and a valid period are chosen. */
  summaryParams: unknown;
  summary: UseQueryResult<ScorecardSummaryReportDto, ApiError>;
}

/**
 * The entry form's live Summary Report (GET /summary-report; nothing is saved). The saved scorecard
 * keeps its own snapshot from submit (BR-SCR-005). A 404 means the employee is outside the caller's
 * scope; a 409 (self, or an HR caller) carries the server's reason.
 */
export function SummaryReportPreview({ entry }: { entry: SummaryReportPreviewEntry }) {
  const { summaryParams, summary } = entry;
  let body;
  if (!summaryParams) {
    body = <p className="text-sm text-muted-foreground">Choose an employee and an evaluation period to see the Summary Report.</p>;
  } else if (summary.isLoading) {
    body = (
      <div className="space-y-3" aria-busy="true" aria-label="Loading the Summary Report">
        <Skeleton className="h-20 w-full" />
        <Skeleton className="h-40 w-full" />
      </div>
    );
  } else if (summary.isError) {
    body = isNotFound(summary.error)
      ? <p role="alert" className="text-sm text-destructive">This employee is not available to you. Choose another employee.</p>
      : <LoadError error={summary.error} what="the Summary Report" onRetry={() => void summary.refetch()} />;
  } else if (summary.data) {
    body = <SummaryReportSection report={summary.data} />;
  }

  return (
    <FormSection
      title="Summary Report"
      description="Attendance for the evaluation period and, for SFR3 departments, the SFR3 cards. It follows the employee and period you choose."
    >
      <div aria-live="polite">{body}</div>
    </FormSection>
  );
}
