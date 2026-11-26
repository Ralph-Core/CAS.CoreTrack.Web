import { IconDownload, IconFileTypePdf } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";
import { formatDateTime } from "@shared/coretrack/lib/recordView";
import { CommentBlock, Panel } from "@features/scorecards/components/RecordPanels";
import { longDate } from "@features/scorecards/lib/format";
import { othersLabel } from "@features/coaching/lib/coachingRules";
import { useCoachingDocuments } from "@features/coaching/hooks/useCoachingDocuments";
import type { CoachingDetailDto } from "@features/coaching/types";

/** Who, where and when: the employee (live position and team), the saved department, the coaching date, the coach. */
export function CoachingInformationPanel({ record }: { record: CoachingDetailDto }) {
  const fields: { label: string; value: string | null | undefined }[] = [
    { label: "Employee", value: record.employeeName },
    { label: "Position", value: record.employeePosition },
    { label: "Campaign/Department", value: record.departmentName },
    { label: "Business Unit", value: record.businessUnit },
    { label: "Coaching Date", value: longDate(record.coachingDate) }, // BR-CCH-003: the save date
    { label: "Supervisor", value: record.supervisorName },
  ];
  return (
    <Panel title="Coaching Information">
      <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-2 lg:grid-cols-3">
        {fields.map((field) => (
          <div key={field.label} className="min-w-0">
            <dt className="text-sm text-muted-foreground">{field.label}</dt>
            <dd className="mt-0.5 text-sm font-semibold break-words">{field.value || "—"}</dd>
          </div>
        ))}
      </dl>
    </Panel>
  );
}

/**
 * The ticked items per checklist, as recorded (BR-CCH-001): a retired item stays listed (BR-CCH-005) and an
 * "Others" tick shows its text (BR-CCH-002). Only the checklists the log has a tick in are shown, and unticked
 * options are not listed, so a later settings change (a checklist or item added after signing) never alters what
 * a log shows, exactly as its PDF (FR M3).
 */
export function ChecklistPanel({ record }: { record: CoachingDetailDto }) {
  const categories = record.checklist
    .map((category) => ({ ...category, ticked: category.items.filter((item) => item.isTicked) }))
    .filter((category) => category.ticked.length > 0);
  return (
    <Panel title="Coaching Checklist">
      {categories.length === 0 ? (
        <p className="text-sm text-muted-foreground">No checklist items were ticked.</p>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2">
          {categories.map((category) => (
            <section key={category.categoryId} aria-label={category.name} className="min-w-0 space-y-1.5">
              <h3 className="text-sm font-medium">{category.name}</h3>
              <ul className="list-disc space-y-1 pl-5 text-sm">
                {category.ticked.map((item) => (
                  <li key={item.itemId} className="break-words">
                    <span className="font-semibold">{item.name}</span>
                    {item.isActive ? null : <span className="text-muted-foreground"> (no longer offered)</span>}
                    {item.requiresExplanation && item.specifics ? (
                      <span className="block whitespace-pre-line text-muted-foreground">
                        {othersLabel(category.code)}: {item.specifics}
                      </span>
                    ) : null}
                  </li>
                ))}
              </ul>
            </section>
          ))}
        </div>
      )}
    </Panel>
  );
}

/** Concern / Issue / Incident (ruling R6), and a migrated log's Start / Stop / Continue Doing when present. */
export function ConcernPanel({ record }: { record: CoachingDetailDto }) {
  const legacy = [
    { label: "Start Doing", text: record.startDoing },
    { label: "Stop Doing", text: record.stopDoing },
    { label: "Continue Doing", text: record.continueDoing },
  ].filter((block) => block.text?.trim());
  return (
    <Panel title="Concern / Issue / Incident">
      <CommentBlock label="Performance concerns or issues" text={record.perfConcerns} rich />
      {legacy.map((block) => <CommentBlock key={block.label} label={block.label} text={block.text} rich />)}
      <CommentBlock label="Supervisor Notes" text={record.supervisorNotes} rich />
    </Panel>
  );
}

/**
 * Supporting Documents (BR-CCH-003): each live PDF downloads through the API (scope checked first). A migrated
 * log's old file is named only: it is not in CoreTrack's file store (ruling R4).
 */
export function AttachmentsPanel({ record }: { record: CoachingDetailDto }) {
  const documents = useCoachingDocuments();
  const none = record.attachments.length === 0 && !record.migratedAttachmentFileName;
  return (
    <Panel title="Supporting Documents">
      {none ? <p className="text-sm text-muted-foreground">No supporting documents.</p> : null}
      <ul className="space-y-2">
        {record.attachments.map((file) => (
          <li key={file.attachmentId} className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg border border-border px-3 py-2 text-sm">
            <IconFileTypePdf aria-hidden className="size-5 shrink-0 text-muted-foreground" />
            <span className="min-w-40 flex-1 break-words">{file.fileName}</span>
            <span className="text-xs text-muted-foreground">{formatBytes(file.sizeBytes)} · {formatDateTime(file.createdAt)}</span>
            <Button type="button" variant="outline" size="sm" onClick={() => void documents.attachment(record.id, file)}>
              <IconDownload aria-hidden />
              Download<span className="sr-only"> {file.fileName}</span>
            </Button>
          </li>
        ))}
        {record.migratedAttachmentFileName ? (
          <li className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg border border-dashed border-border px-3 py-2 text-sm">
            <IconFileTypePdf aria-hidden className="size-5 shrink-0 text-muted-foreground" />
            <span className="min-w-40 flex-1 break-words">{record.migratedAttachmentFileName}</span>
            <span className="text-xs text-muted-foreground">Not available (migrated)</span>
          </li>
        ) : null}
      </ul>
    </Panel>
  );
}

/** The employee's response and commitment (BR-CCH-004), once the log is Completed. */
export function ResponsePanel({ record }: { record: CoachingDetailDto }) {
  return (
    <Panel title="Employee Acknowledgement">
      <CommentBlock label="Employee Response" text={record.employeeResponse} rich />
      <CommentBlock label="Employee Commitment" text={record.employeeCommitment} rich />
    </Panel>
  );
}
