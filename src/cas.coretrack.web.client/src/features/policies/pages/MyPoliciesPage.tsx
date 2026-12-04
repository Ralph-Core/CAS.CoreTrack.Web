import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { mineActions, mineColumns } from "@features/policies/components/mineColumns";
import { filterMine } from "@features/policies/lib/policyRules";
import { useMyPolicies } from "@features/policies/queries";

/**
 * Policy Documents (Home's Policy Documents row links here; ruling R10): the documents assigned to me, or that I
 * acknowledged, newest first (GET /mine). The list is not server-paged, so the search filters it here.
 */
export default function MyPoliciesPage() {
  const records = useMyPolicies();
  const navigate = useNavigate();
  const [search, setSearch] = useState("");
  const rows = filterMine(records.data ?? [], search);

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader title="Policy Documents" description="Read each policy document assigned to you and acknowledge it with your signature." />
      {records.isError ? <LoadError error={records.error} what="your policy documents" onRetry={() => void records.refetch()} /> : null}
      <DataTable
        columns={mineColumns((row) => mineActions(row, (path) => void navigate(path)))}
        data={rows}
        isLoading={records.isLoading}
        total={rows.length}
        search={search}
        onSearchChange={setSearch}
        searchLabel="Search your policy documents"
        emptyMessage={search ? "No policy documents match your search." : "You have no policy documents."}
      />
    </div>
  );
}
