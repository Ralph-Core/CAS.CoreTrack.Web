import { IconInfoCircle } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { EditEmployeeFacts } from "@features/pips/components/EntrySections";
import { IssuesFormSection, ManagerFields, PeriodFormSection } from "@features/pips/components/PipFormSections";
import { PipRecordLoader } from "@features/pips/components/PipRecordLoader";
import { usePipEditForm } from "@features/pips/hooks/usePipEditForm";
import { DEFAULT_MAX_ISSUES } from "@features/pips/lib/issues";
import { pipPath } from "@features/pips/lib/pipRules";
import { usePipForm } from "@features/pips/queries";
import type { PipDetailDto } from "@features/pips/types";

/**
 * Edit a PIP (BR-SIG-002, ruling R9): the entry form's managers, period, duration, month reviews and issues, while
 * the employee has not signed the PIP, for those the server's `canEdit` flag allows. Employee and department are
 * shown, not edited; there is no signature step (the supervisor's stays).
 */
export default function PipEditPage() {
  return <PipRecordLoader>{(record) => <PipEditGate record={record} />}</PipRecordLoader>;
}

function PipEditGate({ record }: { record: PipDetailDto }) {
  const readOnly = useIsReadOnlyView();
  if (readOnly || !record.canEdit) {
    return (
      <div role="status" className="flex flex-wrap items-center gap-3 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
        <IconInfoCircle aria-hidden className="size-4 shrink-0 text-muted-foreground" />
        <p className="min-w-0 flex-1">This PIP cannot be edited. A PIP can be edited until the employee signs it, by its creator or a record admin.</p>
        <Button asChild variant="outline" size="sm"><Link to={pipPath(record.id)}>View the PIP</Link></Button>
      </div>
    );
  }
  // Keyed by id: another PIP starts a fresh form.
  return <PipEditForm key={record.id} record={record} />;
}

function PipEditForm({ record }: { record: PipDetailDto }) {
  const pipForm = usePipForm();
  const edit = usePipEditForm(record, pipForm.data?.maxIssues ?? DEFAULT_MAX_ISSUES);

  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title={`Edit PIP #${record.id}`} description={`Performance Improvement Plan for ${record.employeeName ?? "the employee"}.`} />
      <form noValidate onSubmit={(event) => void edit.save(event)} aria-label="Edit PIP">
        <FormSection title="Employee Information" description="The employee and department stay as saved; the managers can change.">
          <EditEmployeeFacts record={record} />
          <ManagerFields form={edit.content} managers={edit.managers} disabled={edit.isSaving} />
        </FormSection>
        <PeriodFormSection form={edit.content} disabled={edit.isSaving} />
        <IssuesFormSection form={edit.content} disabled={edit.isSaving} maxIssues={edit.maxIssues} ignoreLoadChanges />

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={pipPath(record.id)}>Cancel</Link></Button>
          <Button type="submit" disabled={edit.isSaving}>{edit.isSaving ? "Updating..." : "Update"}</Button>
        </div>
      </form>
    </div>
  );
}
