import { Link } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { Skeleton } from "@shared/components/ui/skeleton";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { EmployeeFormSection, SupervisorSignatureSection } from "@features/pips/components/EntrySections";
import { IssuesFormSection, PeriodFormSection } from "@features/pips/components/PipFormSections";
import { usePipEntryForm } from "@features/pips/hooks/usePipEntryForm";
import { usePipForm } from "@features/pips/queries";
import type { PipFormDto } from "@features/pips/types";

/**
 * PIP Data Entry (old "PIP DATA ENTRY"): Employee Information, PIP Period & Review (read-only Review Length),
 * the Performance Issue cards (as many as the server's default to start), the supervisor's signature, Submit PIP.
 * The form waits for GET /form so the cards start at the server's count.
 */
export default function PipEntryPage() {
  const pipForm = usePipForm();
  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title="PIP Data Entry" description="Enter the Performance Improvement Plan below:" />
      {pipForm.isLoading ? (
        <div className="space-y-4" aria-busy="true" aria-label="Loading the PIP form">
          <Skeleton className="h-40 w-full rounded-xl" />
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      ) : pipForm.isError ? (
        <LoadError error={pipForm.error} what="the PIP form" onRetry={() => void pipForm.refetch()} />
      ) : pipForm.data ? (
        <PipEntryForm pipForm={pipForm.data} />
      ) : null}
    </div>
  );
}

function PipEntryForm({ pipForm }: { pipForm: PipFormDto }) {
  const entry = usePipEntryForm(pipForm);
  return (
    <form noValidate onSubmit={(event) => void entry.submit(event)} aria-label="PIP data entry">
      <EmployeeFormSection entry={entry} />
      <PeriodFormSection form={entry.content} disabled={entry.isSubmitting} />
      <IssuesFormSection form={entry.content} disabled={entry.isSubmitting} maxIssues={entry.maxIssues} />
      <SupervisorSignatureSection entry={entry} />

      <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
        <Button asChild variant="outline"><Link to={ROUTES.pips}>Cancel</Link></Button>
        <Button type="submit" disabled={entry.isSubmitting}>{entry.isSubmitting ? "Submitting..." : "Submit PIP"}</Button>
      </div>
    </form>
  );
}
