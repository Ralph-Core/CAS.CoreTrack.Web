import { IconInfoCircle } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { CascadeSection } from "@features/violationReports/components/CascadeSection";
import { EditEmployeeSection } from "@features/violationReports/components/EntrySections";
import { WriteUpsSection } from "@features/violationReports/components/FormSections";
import { OvrRecordLoader } from "@features/violationReports/components/OvrRecordLoader";
import { useOvrEditForm } from "@features/violationReports/hooks/useOvrEditForm";
import { ovrPath } from "@features/violationReports/lib/ovrRules";
import type { OvrDetailDto } from "@features/violationReports/types";

/**
 * Edit a violation report (BR-SIG-002): the team leads, the ticks and the four summaries, until the employee signs,
 * for those the server's `canEdit` flag allows. The employee is shown, not edited; signatures are not part of an
 * edit (the supervisor signs from the report).
 */
export default function OvrEditPage() {
  return <OvrRecordLoader>{(record) => <OvrEditGate record={record} />}</OvrRecordLoader>;
}

function OvrEditGate({ record }: { record: OvrDetailDto }) {
  const readOnly = useIsReadOnlyView();
  if (readOnly || !record.canEdit) {
    return (
      <div role="status" className="flex flex-wrap items-center gap-3 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
        <IconInfoCircle aria-hidden className="size-4 shrink-0 text-muted-foreground" />
        <p className="min-w-0 flex-1">
          This report cannot be edited. A violation report can be edited until the employee signs it, by its creator or a
          record admin.
        </p>
        <Button asChild variant="outline" size="sm"><Link to={ovrPath(record.id)}>View the report</Link></Button>
      </div>
    );
  }
  // Keyed by id: another report starts a fresh form.
  return <OvrEditForm key={record.id} record={record} />;
}

function OvrEditForm({ record }: { record: OvrDetailDto }) {
  const edit = useOvrEditForm(record);
  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title={`Edit Violation Report #${record.id}`} description={`Ops Violation Report for ${record.employeeName ?? "the employee"}.`} />
      <form noValidate onSubmit={(event) => void edit.save(event)} aria-label="Edit violation report">
        <EditEmployeeSection record={record} edit={edit} />
        <CascadeSection form={edit.form} cascade={edit.cascade} disabled={edit.isSaving} />
        <WriteUpsSection form={edit.form} disabled={edit.isSaving} ignoreLoadChanges />

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={ovrPath(record.id)}>Cancel</Link></Button>
          <Button type="submit" disabled={edit.isSaving}>{edit.isSaving ? "Updating..." : "Update"}</Button>
        </div>
      </form>
    </div>
  );
}
