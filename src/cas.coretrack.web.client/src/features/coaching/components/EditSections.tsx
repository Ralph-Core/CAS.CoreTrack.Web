import { IconArrowBackUp, IconFileTypePdf, IconTrash } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";
import { cn } from "@shared/lib/cn";
import { longDate } from "@features/scorecards/lib/format";
import type { CoachingEdit } from "@features/coaching/hooks/useCoachingEditForm";
import type { CoachingDetailDto } from "@features/coaching/types";

/** Who the log is about, read-only: the employee, the saved department and the coaching date never change on edit. */
export function EditEmployeeSection({ record }: { record: CoachingDetailDto }) {
  const fields = [
    { label: "Employee Name", value: record.employeeName },
    { label: "Campaign/Department", value: record.departmentName }, // BR-CCH-006: saved at create
    { label: "Coaching Date", value: longDate(record.coachingDate) }, // BR-CCH-003: the save date
  ];
  return (
    <FormSection title="Employee Information" description="The employee, department and coaching date stay as saved.">
      <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-3">
        {fields.map((field) => (
          <div key={field.label} className="min-w-0">
            <dt className="text-sm text-muted-foreground">{field.label}</dt>
            <dd className="mt-0.5 text-sm font-semibold break-words">{field.value || "—"}</dd>
          </div>
        ))}
      </dl>
    </FormSection>
  );
}

/**
 * The log's saved PDFs, each with Remove (undo with Keep). A removed one is soft-deleted on save (the file is
 * kept on the server). A migrated log's old file is named only (ruling R4).
 */
export function ExistingAttachments({ record, edit }: { record: CoachingDetailDto; edit: CoachingEdit }) {
  if (record.attachments.length === 0 && !record.migratedAttachmentFileName) return null;
  return (
    <ul aria-label="Saved supporting documents" className="space-y-2">
      {record.attachments.map((file) => {
        const removed = edit.removed.includes(file.attachmentId);
        return (
          <li key={file.attachmentId} className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg border border-border px-3 py-2 text-sm">
            <IconFileTypePdf aria-hidden className="size-5 shrink-0 text-muted-foreground" />
            <span className={cn("min-w-40 flex-1 break-words", removed && "text-muted-foreground line-through")}>{file.fileName}</span>
            <span className="text-xs text-muted-foreground">{removed ? "Removed on update" : formatBytes(file.sizeBytes)}</span>
            <Button
              type="button" variant="ghost" size="sm" disabled={edit.isSaving}
              aria-label={`${removed ? "Keep" : "Remove"} ${file.fileName}`} onClick={() => edit.toggleRemoved(file.attachmentId)}
            >
              {removed ? <IconArrowBackUp aria-hidden /> : <IconTrash aria-hidden />}
              {removed ? "Keep" : "Remove"}
            </Button>
          </li>
        );
      })}
      {record.migratedAttachmentFileName ? (
        <li className="flex flex-wrap items-center gap-x-3 rounded-lg border border-dashed border-border px-3 py-2 text-sm">
          <IconFileTypePdf aria-hidden className="size-5 shrink-0 text-muted-foreground" />
          <span className="min-w-40 flex-1 break-words">{record.migratedAttachmentFileName}</span>
          <span className="text-xs text-muted-foreground">Not available (migrated)</span>
        </li>
      ) : null}
    </ul>
  );
}
