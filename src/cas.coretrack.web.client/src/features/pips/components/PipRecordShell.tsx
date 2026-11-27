import type { ReactNode } from "react";
import { RecordPageShell } from "@shared/coretrack/components/RecordPageShell";
import { PipEmployeePanel, PipIssuesPanel, PipPeriodPanel } from "@features/pips/components/PipPanels";
import { pipFacts, pipSignatures, pipSubtitle } from "@features/pips/lib/recordView";
import type { PipDetailDto } from "@features/pips/types";

interface PipRecordShellProps {
  record: PipDetailDto;
  /** Header buttons (Download PDF, Edit, Delete). */
  actions?: ReactNode;
  /** The Signatures panel's footer, e.g. the employee's "Sign PIP" button. */
  signatureFooter?: ReactNode;
  notice?: ReactNode;
  /** The Weekly Check-in Logs, after the PIP's panels. */
  children?: ReactNode;
}

/**
 * A PIP on a record page (old View Detail, prototype look): Employee Information, PIP Period & Review, Performance
 * Issues, then the page's check-in logs, and the Signatures side panel with its timeline. The lock banner follows
 * the server's `isSignedByEmployee` (the PIP itself; check-ins carry their own lock).
 */
export function PipRecordShell({ record, actions, signatureFooter, notice, children }: PipRecordShellProps) {
  return (
    <RecordPageShell
      person={{ name: record.employeeName || "Employee", subtitle: pipSubtitle(record) }}
      recordLabel={`PIP #${record.id}`}
      status={record.status}
      actions={actions}
      facts={pipFacts(record)}
      locked={record.isSignedByEmployee}
      lockMessage={
        <>
          <span className="font-semibold">This PIP has been signed by the employee.</span>{" "}
          <span className="text-muted-foreground">It can no longer be edited. Weekly check-ins can still be added.</span>
        </>
      }
      notice={notice}
      signatures={{
        signatures: pipSignatures(record),
        status: record.status,
        created: { at: record.createdAt, by: record.supervisorName },
        footer: signatureFooter,
      }}
    >
      <PipEmployeePanel record={record} />
      <PipPeriodPanel record={record} />
      <PipIssuesPanel record={record} />
      {children}
    </RecordPageShell>
  );
}
