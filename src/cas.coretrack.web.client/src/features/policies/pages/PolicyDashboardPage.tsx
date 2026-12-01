import { useState } from "react";
import { IconUpload } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { LoadError } from "@features/scorecards/components/LoadError";
import { POLICY_SORT_KEYS, policyColumns } from "@features/policies/components/columns";
import { PolicyCards } from "@features/policies/components/PolicyCards";
import { PolicyPreviewDialog } from "@features/policies/components/PolicyPreviewDialog";
import { PolicyToolbar } from "@features/policies/components/PolicyToolbar";
import { UploadPolicyDialog } from "@features/policies/components/UploadPolicyDialog";
import { usePolicyDashboard } from "@features/policies/hooks/usePolicyDashboard";
import { usePolicyPreview } from "@features/policies/hooks/usePolicyDocuments";
import { usePolicyRowActions } from "@features/policies/hooks/usePolicyRowActions";
import { POLICY_PERMISSIONS } from "@features/policies/lib/policyRules";

const EMPTY = "No policy documents found.";

/**
 * Policy dashboard (old "Document Policy Summary"): the documents in the caller's manage reach (ruling R10), as
 * cards (default) or a server-paged table, with search, the Department filter and the row menu; Upload Document
 * Policy for the types holding policy.create.
 */
export default function PolicyDashboardPage() {
  const dashboard = usePolicyDashboard();
  const preview = usePolicyPreview();
  const actionsFor = usePolicyRowActions(preview.open);
  const readOnly = useIsReadOnlyView();
  const [uploading, setUploading] = useState(false);
  const { table, records } = dashboard;
  const toolbar = <PolicyToolbar dashboard={dashboard} />;

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader
        title="Document Policy Summary"
        description="Policy documents and how many of their employees have acknowledged them."
        action={
          // Admin previews never publish, even when the permission is held.
          readOnly ? null : (
            <Can permission={POLICY_PERMISSIONS.create}>
              <Button onClick={() => setUploading(true)} aria-label="Upload Document Policy">
                <IconUpload aria-hidden /><span className="sm:hidden">Upload</span><span className="hidden sm:inline">Upload Document Policy</span>
              </Button>
            </Can>
          )
        }
      />

      {records.isError ? <LoadError error={records.error} what="the policy documents" onRetry={() => void records.refetch()} /> : null}

      {dashboard.viewMode === "cards" ? (
        <PolicyCards dashboard={dashboard} actionsFor={actionsFor} toolbar={toolbar} emptyMessage={EMPTY} />
      ) : (
        <DataTable
          columns={policyColumns(actionsFor)}
          data={records.data?.data ?? []}
          isLoading={records.isLoading}
          total={records.data?.recordsFiltered ?? 0}
          page={table.page}
          pageSize={table.pageSize}
          sortColumn={table.sortColumn}
          sortDirection={table.sortDirection}
          search={table.search}
          sortKeyFor={(columnId) => POLICY_SORT_KEYS[columnId]}
          onSearchChange={(value) => { table.setSearch(value); table.onPageChange(1); }}
          onSort={table.onSort}
          onPageChange={table.onPageChange}
          searchLabel="Search policy documents"
          emptyMessage={EMPTY}
          toolbar={toolbar}
        />
      )}

      <UploadPolicyDialog open={uploading} onClose={() => setUploading(false)} />
      <PolicyPreviewDialog target={preview.target} onClose={preview.close} />
    </div>
  );
}
