import { useState } from "react";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { coachingColumns } from "@features/coaching/components/columns";
import { TemplateDownloadDialog } from "@features/coaching/components/TemplateDownloadDialog";
import { useTemplateDownload } from "@features/coaching/hooks/useCoachingDocuments";
import { useCoachingRowActions } from "@features/coaching/hooks/useCoachingRowActions";
import { filterCoaching } from "@features/coaching/lib/recordView";
import { useMyCoaching } from "@features/coaching/queries";

/**
 * Coaching Records (Home's Coaching row links here): every log about the signed-in employee, every status,
 * newest first (GET /mine). Pending rows offer Acknowledge. The list is not server-paged, so the search filters
 * it here.
 */
export default function MyCoachingPage() {
  const records = useMyCoaching();
  const download = useTemplateDownload();
  const actionsFor = useCoachingRowActions({ mine: true, onDownload: download.open });
  const [search, setSearch] = useState("");
  const rows = filterCoaching(records.data ?? [], search);

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader
        title="Coaching Records"
        description="Your coaching logs. Acknowledge the ones waiting for your response and signature."
      />
      {records.isError ? <LoadError error={records.error} what="your coaching logs" onRetry={() => void records.refetch()} /> : null}
      <DataTable
        columns={coachingColumns(actionsFor)}
        data={rows}
        isLoading={records.isLoading}
        total={rows.length}
        search={search}
        onSearchChange={setSearch}
        searchLabel="Search your coaching logs"
        emptyMessage={search ? "No coaching logs match your search." : "You have no coaching logs yet."}
      />
      <TemplateDownloadDialog download={download} />
    </div>
  );
}
