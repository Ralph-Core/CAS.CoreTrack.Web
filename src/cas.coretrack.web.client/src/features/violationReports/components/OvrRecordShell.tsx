import type { ReactNode } from "react";
import { RecordPageShell } from "@shared/coretrack/components/RecordPageShell";
import { OvrEmployeePanel, OvrViolationPanel, OvrWriteUpsPanel } from "@features/violationReports/components/OvrPanels";
import { lockDetail, ovrFacts, ovrSignatures, ovrSubtitle } from "@features/violationReports/lib/recordView";
import type { OvrDetailDto } from "@features/violationReports/types";

interface OvrRecordShellProps {
  record: OvrDetailDto;
  /** Header buttons (Download PDF, Edit, Delete). */
  actions?: ReactNode;
  /** The Signatures panel's footer ("Sign as Supervisor", "Review and Sign"). */
  signatureFooter?: ReactNode;
  notice?: ReactNode;
  /** After the report's panels, e.g. the acknowledgement form. */
  children?: ReactNode;
}

/**
 * An OVR on a record page: Employee Information, Violation Details, Summaries, and the Signatures side panel with
 * its timeline (Supervisor, then Employee; BR-OVR-004). The lock banner follows the server's `isSignedByEmployee`
 * (BR-SIG-002).
 */
export function OvrRecordShell({ record, actions, signatureFooter, notice, children }: OvrRecordShellProps) {
  return (
    <RecordPageShell
      person={{ name: record.employeeName || "Employee", subtitle: ovrSubtitle(record) }}
      recordLabel={`Violation Report #${record.id}`}
      status={record.status}
      actions={actions}
      facts={ovrFacts(record)}
      locked={record.isSignedByEmployee}
      lockMessage={
        <>
          <span className="font-semibold">This report has been signed by the employee.</span>{" "}
          <span className="text-muted-foreground">{lockDetail(record)}</span>
        </>
      }
      notice={notice}
      signatures={{
        signatures: ovrSignatures(record),
        status: record.status,
        created: { at: record.createdAt, by: record.supervisorName },
        footer: signatureFooter,
      }}
    >
      <OvrEmployeePanel record={record} />
      <OvrViolationPanel record={record} />
      <OvrWriteUpsPanel record={record} />
      {children}
    </RecordPageShell>
  );
}
