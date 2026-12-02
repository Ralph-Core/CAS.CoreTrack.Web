import { useState } from "react";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { ovrColumns } from "@features/violationReports/components/columns";
import { useOvrRowActions } from "@features/violationReports/hooks/useOvrRowActions";
import { filterOvrs } from "@features/violationReports/lib/recordView";
import { useMyOvrs } from "@features/violationReports/queries";

/**
 * Violation Records (Home's Violation row links here): every report about the signed-in employee, every status,
 * newest first (GET /mine). A report not yet signed by the employee offers Review and Sign. The list is not
 * server-paged, so the search filters it here.
 */
export default function MyOvrsPage() {
  const records = useMyOvrs();
  const actionsFor = useOvrRowActions({ mine: true });
  const [search, setSearch] = useState("");
  const rows = filterOvrs(records.data ?? [], search);

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader
        title="Violation Records"
        description="Violation reports about you. Review and sign the ones waiting for your signature."
      />
      {records.isError ? <LoadError error={records.error} what="your violation reports" onRetry={() => void records.refetch()} /> : null}
      <DataTable
        columns={ovrColumns(actionsFor)}
        data={rows}
        isLoading={records.isLoading}
        total={rows.length}
        search={search}
        onSearchChange={setSearch}
        searchLabel="Search your violation reports"
        emptyMessage={search ? "No violation reports match your search." : "You have no violation reports."}
      />
    </div>
  );
}
