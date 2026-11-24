import { useState } from "react";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { scorecardColumns } from "@features/scorecards/components/columns";
import { useScorecardRowActions } from "@features/scorecards/hooks/useScorecardRowActions";
import { filterRecords } from "@features/scorecards/lib/format";
import { useMyScorecards } from "@features/scorecards/queries";

/**
 * Scorecard Records (Home's Scorecard row links here): every scorecard about the signed-in
 * employee, every status, newest evaluation first (GET /mine). Pending rows offer Acknowledge.
 * The list is not server-paged, so the search filters it here.
 */
export default function MyScorecardsPage() {
  const records = useMyScorecards();
  const actionsFor = useScorecardRowActions({ mine: true });
  const [search, setSearch] = useState("");
  const rows = filterRecords(records.data ?? [], search);

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader title="Scorecard Records" description="Your scorecards. Acknowledge the ones waiting for your signature." />
      {records.isError ? <LoadError error={records.error} what="your scorecards" onRetry={() => void records.refetch()} /> : null}
      <DataTable
        columns={scorecardColumns(actionsFor)}
        data={rows}
        isLoading={records.isLoading}
        total={rows.length}
        search={search}
        onSearchChange={setSearch}
        searchLabel="Search your scorecards"
        emptyMessage={search ? "No scorecards match your search." : "You have no scorecards yet."}
      />
    </div>
  );
}
