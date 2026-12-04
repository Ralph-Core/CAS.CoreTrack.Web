import { useState } from "react";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { SignatureDialog } from "@shared/coretrack/components/SignatureDialog";
import { AddEmployeeDialog } from "@features/policies/components/AddEmployeeDialog";
import { ManagementSignaturesPanel } from "@features/policies/components/ManagementSignaturesPanel";
import { PolicyLoader } from "@features/policies/components/PolicyLoader";
import { PolicyPreviewDialog } from "@features/policies/components/PolicyPreviewDialog";
import { StatusFilter } from "@features/policies/components/StatusFilter";
import { SummaryHeader } from "@features/policies/components/SummaryHeader";
import { summaryColumns } from "@features/policies/components/summaryColumns";
import { usePolicyDelete, usePolicyPreview } from "@features/policies/hooks/usePolicyDocuments";
import { usePolicySummaryPage, type PolicySummaryPageState } from "@features/policies/hooks/usePolicySummaryPage";
import { useSummaryRowActions } from "@features/policies/hooks/useSummaryRowActions";
import { deleteWording } from "@features/policies/lib/policyRules";
import type { PolicySummaryDto } from "@features/policies/types";

/**
 * Document Summary (old DocumentSummary.jsx; ruling R10): the document and its figures, the employees with their
 * status (filter All / Acknowledged / Pending, name search), Management Signatures, Sign Copy, Add Employee, Preview
 * and Delete. Every action follows the server's flags for this viewer.
 */
export default function PolicySummaryPage() {
  const page = usePolicySummaryPage();
  return (
    <PolicyLoader id={page.id} query={page.summary} what="the document summary">
      {(summary) => <PolicySummary page={page} summary={summary} />}
    </PolicyLoader>
  );
}

function PolicySummary({ page, summary }: { page: PolicySummaryPageState; summary: PolicySummaryDto }) {
  const preview = usePolicyPreview();
  const remove = usePolicyDelete();
  const [adding, setAdding] = useState(false);
  const actionsFor = useSummaryRowActions(summary, preview.open, (employee) => page.setSigning({ kind: "copy", employee }));
  const { signing } = page;
  const wording = deleteWording(summary.documentName);

  return (
    <div className="min-w-0 space-y-6">
      <PageHeader title="Document Summary" description="Overview of document policies signed or not signed by the employee." />
      <SummaryHeader
        summary={summary}
        onPreview={() => preview.open({ id: summary.documentId, documentName: summary.documentName })}
        onAddEmployee={() => setAdding(true)}
        onDelete={remove.askToDelete}
      />

      {/* The signatures come first (reading order); side by side, on the right, only where the table still fits. */}
      <div className="grid min-w-0 gap-6 2xl:grid-cols-[minmax(0,1fr)_20rem]">
        <ManagementSignaturesPanel
          signers={summary.signers}
          onSign={(signer) => page.setSigning({ kind: "management", signer })}
          className="2xl:order-2"
        />
        <section aria-label="Employees" className="min-w-0 2xl:order-1">
          <DataTable
            columns={summaryColumns(actionsFor)}
            data={summary.employees}
            isLoading={page.summary.isFetching && page.summary.isPlaceholderData}
            total={summary.employees.length}
            search={page.search}
            onSearchChange={page.setSearch}
            searchLabel="Search employees by name"
            emptyMessage={page.search || page.status !== "all" ? "No employees match the filter." : "No employees are assigned to this document."}
            toolbar={<StatusFilter value={page.status} onChange={page.changeStatus} />}
          />
        </section>
      </div>

      <SignatureDialog
        open={signing !== null}
        onOpenChange={(open) => !open && page.setSigning(null)}
        title={signing?.kind === "management" ? `Sign as ${signing.signer.roleLabel}` : `Sign ${signing?.employee.employeeName ?? "the employee"}'s copy`}
        description={signing?.kind === "management"
          ? "Your signature is stamped into every copy of this document in this role."
          : "Your signature is stamped into this employee's copy in place of the management signature."}
        confirmLabel={signing?.kind === "management" && signing.signer.signed ? "Re-sign" : "Sign"}
        onSign={page.sign}
      />
      <AddEmployeeDialog documentId={summary.documentId} documentName={summary.documentName} open={adding} onClose={() => setAdding(false)} />
      <PolicyPreviewDialog target={preview.target} onClose={preview.close} />
      <ConfirmDialog
        open={remove.confirming}
        title={wording.title}
        description={wording.description}
        confirmLabel={wording.confirmLabel}
        isPending={remove.isDeleting}
        onConfirm={() => void remove.deleteFromSummary(summary.documentId)}
        onCancel={remove.cancelDelete}
      />
    </div>
  );
}
