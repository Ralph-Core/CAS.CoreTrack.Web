import { IconInfoCircle } from "@tabler/icons-react";
import { useAuth } from "@app/providers/AuthProvider";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { AcknowledgePanel } from "@features/performanceEvaluations/components/AcknowledgePanel";
import { EvaluationRecordLoader } from "@features/performanceEvaluations/components/EvaluationRecordLoader";
import { EvaluationRecordShell } from "@features/performanceEvaluations/components/EvaluationRecordShell";
import { canAcknowledge } from "@features/performanceEvaluations/lib/evaluationRules";
import type { EvaluationDetailDto } from "@features/performanceEvaluations/types";

/**
 * Employee acknowledgement (prototype "Employee page"): the evaluation read-only, then Sign Here, which
 * submits on the signature alone (BR-PEV-005). No SFR3 card on this page at all, so no SFR3 Aggregate
 * (review focus 4).
 */
export default function EvaluationAcknowledgePage() {
  return <EvaluationRecordLoader>{(record) => <EvaluationAcknowledge record={record} />}</EvaluationRecordLoader>;
}

/** Why the signature is not offered, or null when it is. The server refuses the same cases (409). */
function blockedReason(record: EvaluationDetailDto, me: number | undefined, readOnly: boolean): string | null {
  if (record.isSignedByEmployee || record.status !== "Pending") return null; // the lock banner says it
  if (readOnly) return "Acknowledging is turned off in this read-only view.";
  if (!canAcknowledge(record, me)) return "Only the employee this evaluation is about can acknowledge it.";
  return null;
}

function EvaluationAcknowledge({ record }: { record: EvaluationDetailDto }) {
  const { user } = useAuth();
  const readOnly = useIsReadOnlyView();
  const reason = blockedReason(record, user?.referenceId, readOnly);
  const showSign = !readOnly && canAcknowledge(record, user?.referenceId);

  return (
    <EvaluationRecordShell
      record={record}
      includeSfr3={false}
      notice={
        reason ? (
          <p role="status" className="flex items-start gap-2 rounded-lg border border-border bg-muted px-4 py-3 text-sm">
            <IconInfoCircle aria-hidden className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
            {reason}
          </p>
        ) : null
      }
    >
      {showSign ? <AcknowledgePanel id={record.id} version={record.version} employeeName={record.employeeName} /> : null}
    </EvaluationRecordShell>
  );
}
