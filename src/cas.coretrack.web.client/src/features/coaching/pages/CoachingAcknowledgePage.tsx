import { IconInfoCircle } from "@tabler/icons-react";
import { useAuth } from "@app/providers/AuthProvider";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { AcknowledgeFormPanel } from "@features/coaching/components/AcknowledgeFormPanel";
import { CoachingRecordLoader } from "@features/coaching/components/CoachingRecordLoader";
import { CoachingRecordShell } from "@features/coaching/components/CoachingRecordShell";
import { canAcknowledge } from "@features/coaching/lib/coachingRules";
import type { CoachingDetailDto } from "@features/coaching/types";

/**
 * Employee acknowledgement (old EmployeeAcknowledgement.jsx): the coaching log read-only, then Employee Response,
 * Employee Commitment, Sign Here and Submit (BR-CCH-004). Only the coached employee is offered the form
 * (BR-ACC-002); the server refuses anyone else (409).
 */
export default function CoachingAcknowledgePage() {
  return <CoachingRecordLoader>{(record) => <CoachingAcknowledge record={record} />}</CoachingRecordLoader>;
}

/** Why the form is not offered, or null when it is. The server refuses the same cases (409). */
function blockedReason(record: CoachingDetailDto, me: number | undefined, readOnly: boolean): string | null {
  if (record.isSignedByEmployee || record.status !== "Pending") return null; // the lock banner says it
  if (readOnly) return "Acknowledging is turned off in this read-only view.";
  if (!canAcknowledge(record, me)) return "Only the employee this coaching log is about can acknowledge it.";
  return null;
}

function CoachingAcknowledge({ record }: { record: CoachingDetailDto }) {
  const { user } = useAuth();
  const readOnly = useIsReadOnlyView();
  const reason = blockedReason(record, user?.referenceId, readOnly);
  const showForm = !readOnly && canAcknowledge(record, user?.referenceId);

  return (
    <CoachingRecordShell
      record={record}
      notice={
        reason ? (
          <p role="status" className="flex items-start gap-2 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
            <IconInfoCircle aria-hidden className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
            {reason}
          </p>
        ) : null
      }
    >
      {/* After a 409 reload the panel stays mounted: what was typed is kept and the new version is sent next time. */}
      {showForm ? <AcknowledgeFormPanel id={record.id} version={record.version} employeeName={record.employeeName} /> : null}
    </CoachingRecordShell>
  );
}
