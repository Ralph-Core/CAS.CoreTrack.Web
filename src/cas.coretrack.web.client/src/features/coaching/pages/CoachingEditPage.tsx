import { IconInfoCircle } from "@tabler/icons-react";
import { Link } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { CoachingRecordLoader } from "@features/coaching/components/CoachingRecordLoader";
import { EditEmployeeSection, ExistingAttachments } from "@features/coaching/components/EditSections";
import {
  AttachmentsFormSection, ChecklistFormSection, ConcernFormSection,
} from "@features/coaching/components/FormSections";
import { useCoachingEditForm } from "@features/coaching/hooks/useCoachingEditForm";
import { canOfferEdit, coachingPath } from "@features/coaching/lib/coachingRules";
import type { CoachingDetailDto } from "@features/coaching/types";

/**
 * Edit a coaching log (BR-CCH-004 / BR-SIG-002): the entry form's checklists, concern fields and supporting
 * documents, while the log is Pending, for Admin/OM/BPM or its creator. Employee, department and coaching date
 * are shown, not edited; there is no signature step (the supervisor's stays).
 */
export default function CoachingEditPage() {
  return <CoachingRecordLoader>{(record) => <CoachingEditGate record={record} />}</CoachingRecordLoader>;
}

function CoachingEditGate({ record }: { record: CoachingDetailDto }) {
  const { user, accessTypes } = useAuth();
  const readOnly = useIsReadOnlyView();
  if (readOnly || !canOfferEdit(record, { accessTypes, me: user?.referenceId })) {
    return (
      <div role="status" className="flex flex-wrap items-center gap-3 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
        <IconInfoCircle aria-hidden className="size-4 shrink-0 text-muted-foreground" />
        <p className="min-w-0 flex-1">This coaching log cannot be edited. Only a Pending log can be, by its creator or a record admin.</p>
        <Button asChild variant="outline" size="sm"><Link to={coachingPath(record.id)}>View the log</Link></Button>
      </div>
    );
  }
  // Keyed by id: another log starts a fresh form.
  return <CoachingEditForm key={record.id} record={record} />;
}

function CoachingEditForm({ record }: { record: CoachingDetailDto }) {
  const edit = useCoachingEditForm(record);

  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title={`Edit Coaching #${record.id}`} description={`Coaching log for ${record.employeeName ?? "the employee"}.`} />
      <form noValidate onSubmit={(event) => void edit.save(event)} aria-label="Edit coaching log">
        <EditEmployeeSection record={record} />
        <ChecklistFormSection form={edit.content} disabled={edit.isSaving} />
        <ConcernFormSection form={edit.content} disabled={edit.isSaving} ignoreLoadChanges />
        <AttachmentsFormSection form={edit.content} disabled={edit.isSaving} existing={<ExistingAttachments record={record} edit={edit} />} />

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={coachingPath(record.id)}>Cancel</Link></Button>
          <Button type="submit" disabled={edit.isSaving}>{edit.isSaving ? "Updating..." : "Update"}</Button>
        </div>
      </form>
    </div>
  );
}
