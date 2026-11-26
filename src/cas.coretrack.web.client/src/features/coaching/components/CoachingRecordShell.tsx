import type { ReactNode } from "react";
import { RecordPageShell } from "@shared/coretrack/components/RecordPageShell";
import {
  AttachmentsPanel, ChecklistPanel, CoachingInformationPanel, ConcernPanel, ResponsePanel,
} from "@features/coaching/components/CoachingPanels";
import { coachingFacts, coachingSignatures, coachingSubtitle } from "@features/coaching/lib/recordView";
import type { CoachingDetailDto } from "@features/coaching/types";

interface CoachingRecordShellProps {
  record: CoachingDetailDto;
  /** Header buttons (Download, Edit). */
  actions?: ReactNode;
  /** The Signatures panel's footer, e.g. the employee's "Acknowledge Coaching" button. */
  signatureFooter?: ReactNode;
  notice?: ReactNode;
  /** Extra content after the panels (the acknowledgement form). */
  children?: ReactNode;
}

/**
 * A coaching log on a record page (old View layout, prototype look): Coaching Information, the ticked
 * checklists, Concern / Issue / Incident, Supporting Documents, the employee's response once Completed, and the
 * Signatures side panel with its timeline. The lock banner follows the server's `isSignedByEmployee` (BR-CCH-004).
 */
export function CoachingRecordShell({ record, actions, signatureFooter, notice, children }: CoachingRecordShellProps) {
  return (
    <RecordPageShell
      person={{ name: record.employeeName || "Employee", subtitle: coachingSubtitle(record) }}
      recordLabel={`Coaching #${record.id}`}
      status={record.status}
      actions={actions}
      facts={coachingFacts(record)}
      locked={record.isSignedByEmployee}
      lockMessage={
        <>
          <span className="font-semibold">This coaching log has been acknowledged by the employee.</span>{" "}
          <span className="text-muted-foreground">It is locked and can no longer be edited.</span>
        </>
      }
      notice={notice}
      signatures={{
        signatures: coachingSignatures(record),
        status: record.status,
        created: { at: record.createdAt, by: record.supervisorName },
        footer: signatureFooter,
      }}
    >
      <CoachingInformationPanel record={record} />
      <ChecklistPanel record={record} />
      <ConcernPanel record={record} />
      <AttachmentsPanel record={record} />
      {record.isSignedByEmployee ? <ResponsePanel record={record} /> : null}
      {children}
    </RecordPageShell>
  );
}
