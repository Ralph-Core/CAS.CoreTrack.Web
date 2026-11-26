import { IconInfoCircle } from "@tabler/icons-react";
import { useAuth } from "@app/providers/AuthProvider";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { AcknowledgeFormPanel } from "@features/scorecards/components/AcknowledgeFormPanel";
import { ScorecardRecordLoader } from "@features/scorecards/components/ScorecardRecordLoader";
import { ScorecardRecordShell } from "@features/scorecards/components/ScorecardRecordShell";
import { canAcknowledge } from "@features/scorecards/lib/scorecardRules";
import type { ScorecardDetailDto } from "@features/scorecards/types";

/**
 * Employee acknowledgement: the scorecard, then Agent Comments/Commitments + Sign Here + Submit.
 * No SFR3 card on this page at all (BR-SCR-003; the old page showed them, open question (p)).
 */
export default function ScorecardAcknowledgePage() {
  return <ScorecardRecordLoader>{(record) => <ScorecardAcknowledge record={record} />}</ScorecardRecordLoader>;
}

/** Why the form is not offered, or null when it is. The server refuses the same cases (409). */
function blockedReason(record: ScorecardDetailDto, me: number | undefined, readOnly: boolean): string | null {
  if (record.isSignedByEmployee || record.status !== "Pending") return null; // the lock banner says it
  if (readOnly) return "Acknowledging is turned off in this read-only view.";
  if (!canAcknowledge(record, me)) return "Only the employee this scorecard is about can acknowledge it.";
  return null;
}

function ScorecardAcknowledge({ record }: { record: ScorecardDetailDto }) {
  const { user } = useAuth();
  const readOnly = useIsReadOnlyView();
  const reason = blockedReason(record, user?.referenceId, readOnly);
  const showForm = !readOnly && canAcknowledge(record, user?.referenceId);

  return (
    <ScorecardRecordShell
      record={record}
      includeSfr3={false}
      showAgentComments={!showForm}
      notice={
        reason ? (
          <p role="status" className="flex items-start gap-2 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
            <IconInfoCircle aria-hidden className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
            {reason}
          </p>
        ) : null
      }
    >
      {showForm ? <AcknowledgeFormPanel id={record.id} version={record.version} employeeName={record.employeeName} /> : null}
    </ScorecardRecordShell>
  );
}
