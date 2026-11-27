import { useState } from "react";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { pipColumns } from "@features/pips/components/columns";
import { usePipRowActions } from "@features/pips/hooks/usePipRowActions";
import { filterPips } from "@features/pips/lib/recordView";
import { useMyPips } from "@features/pips/queries";

/**
 * PIP Records (Home's PIP row links here): every PIP about the signed-in employee, every status, newest first
 * (GET /mine). Pending rows offer Review and Sign (the PIP and its check-ins). The list is not server-paged, so
 * the search filters it here.
 */
export default function MyPipsPage() {
  const records = useMyPips();
  const actionsFor = usePipRowActions({ mine: true });
  const [search, setSearch] = useState("");
  const rows = filterPips(records.data ?? [], search);

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader
        title="PIP Records"
        description="Your Performance Improvement Plans. Sign the ones and the weekly check-ins waiting for your signature."
      />
      {records.isError ? <LoadError error={records.error} what="your PIPs" onRetry={() => void records.refetch()} /> : null}
      <DataTable
        columns={pipColumns(actionsFor)}
        data={rows}
        isLoading={records.isLoading}
        total={rows.length}
        search={search}
        onSearchChange={setSearch}
        searchLabel="Search your PIPs"
        emptyMessage={search ? "No PIPs match your search." : "You have no PIPs."}
      />
    </div>
  );
}
