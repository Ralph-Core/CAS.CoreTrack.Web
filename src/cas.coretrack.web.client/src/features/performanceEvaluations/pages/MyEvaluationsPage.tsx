import { useState } from "react";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { filterRecords } from "@features/scorecards/lib/format";
import { evaluationColumns } from "@features/performanceEvaluations/components/columns";
import { useEvaluationRowActions } from "@features/performanceEvaluations/hooks/useEvaluationRowActions";
import { useMyEvaluations } from "@features/performanceEvaluations/queries";

/**
 * Performance Evaluation Records (Home's Performance Evaluation row links here): every evaluation about
 * the signed-in employee, every status, newest first (GET /mine). Pending rows offer Acknowledge. The list
 * is not server-paged, so the search filters it here.
 */
export default function MyEvaluationsPage() {
  const records = useMyEvaluations();
  const actionsFor = useEvaluationRowActions({ mine: true });
  const [search, setSearch] = useState("");
  const rows = filterRecords(records.data ?? [], search);

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader
        title="Performance Evaluation Records"
        description="Your performance evaluations. Acknowledge the ones waiting for your signature."
      />
      {records.isError ? <LoadError error={records.error} what="your evaluations" onRetry={() => void records.refetch()} /> : null}
      <DataTable
        columns={evaluationColumns(actionsFor)}
        data={rows}
        isLoading={records.isLoading}
        total={rows.length}
        search={search}
        onSearchChange={setSearch}
        searchLabel="Search your evaluations"
        emptyMessage={search ? "No evaluations match your search." : "You have no performance evaluations yet."}
      />
    </div>
  );
}
