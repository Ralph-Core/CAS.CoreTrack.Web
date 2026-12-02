import { IconInfoCircle } from "@tabler/icons-react";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import { AcknowledgeFormPanel } from "@features/violationReports/components/AcknowledgeFormPanel";
import { OvrRecordLoader } from "@features/violationReports/components/OvrRecordLoader";
import { OvrRecordShell } from "@features/violationReports/components/OvrRecordShell";
import { acknowledgeBlockedReason } from "@features/violationReports/lib/recordView";
import type { OvrDetailDto } from "@features/violationReports/types";

/**
 * Employee acknowledgement (old EmployeeAcknowledgement.jsx): the report read-only, then Employee Comments and
 * Commitments, the signature and Submit (BR-OVR-004). Only the report's employee is offered the form, once (the
 * server's `canAcknowledge`); the server refuses anyone else (409).
 */
export default function OvrAcknowledgePage() {
  return <OvrRecordLoader>{(record) => <OvrAcknowledge record={record} />}</OvrRecordLoader>;
}

function OvrAcknowledge({ record }: { record: OvrDetailDto }) {
  const readOnly = useIsReadOnlyView();
  const reason = acknowledgeBlockedReason(record, readOnly);
  const showForm = !readOnly && record.canAcknowledge;

  return (
    <OvrRecordShell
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
    </OvrRecordShell>
  );
}
