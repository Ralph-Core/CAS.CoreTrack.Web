import type { ReactNode } from "react";
import { RecordPageShell } from "@shared/coretrack/components/RecordPageShell";
import { CommentBlock, EmployeeInformationPanel, Panel } from "@features/scorecards/components/RecordPanels";
import { SummaryReportSection } from "@features/scorecards/components/SummaryReportSection";
import { scorecardFacts, scorecardSignatures, scorecardSubtitle } from "@features/scorecards/lib/recordView";
import type { ScorecardDetailDto } from "@features/scorecards/types";

interface ScorecardRecordShellProps {
  record: ScorecardDetailDto;
  /** Header buttons (Download, Email). */
  actions?: ReactNode;
  /** The Signatures panel's footer, e.g. the subject's "Acknowledge Scorecard" button. */
  signatureFooter?: ReactNode;
  /** False on the acknowledgement page: no SFR3 card there (BR-SCR-003). */
  includeSfr3: boolean;
  /** Show the stored Agent Comments/Commitments (the acknowledgement page shows its own field while unsigned). */
  showAgentComments: boolean;
  notice?: ReactNode;
  /** Extra panels after Comments (the acknowledgement form). */
  children?: ReactNode;
}

/**
 * A scorecard on a record page (old View / EmployeeAcknowledgement layout, prototype look):
 * Employee Information, Evaluation Summary Report, Comments, and the Signatures side panel with
 * its timeline. The lock banner follows the server's `isSignedByEmployee` (BR-SIG-002).
 */
export function ScorecardRecordShell({
  record, actions, signatureFooter, includeSfr3, showAgentComments, notice, children,
}: ScorecardRecordShellProps) {
  return (
    <RecordPageShell
      person={{ name: record.employeeName || "Employee", subtitle: scorecardSubtitle(record) }}
      recordLabel={`Scorecard #${record.id}`}
      status={record.status}
      actions={actions}
      facts={scorecardFacts(record)}
      locked={record.isSignedByEmployee}
      lockMessage={
        <>
          <span className="font-semibold">This scorecard has been acknowledged by the employee.</span>{" "}
          <span className="text-muted-foreground">It is locked and can no longer be edited.</span>
        </>
      }
      notice={notice}
      signatures={{
        signatures: scorecardSignatures(record),
        status: record.status,
        created: { at: record.createdAt, by: record.evaluatorName },
        footer: signatureFooter,
      }}
    >
      <EmployeeInformationPanel record={record} />
      <Panel title="Evaluation Summary Report">
        <SummaryReportSection report={record.summaryReport} includeSfr3={includeSfr3} />
      </Panel>
      <Panel title="Comments">
        <CommentBlock label="Supervisor Comments" text={record.supervisorComments} rich />
        {showAgentComments ? <CommentBlock label="Agent Comments/Commitments" text={record.agentComments} /> : null}
      </Panel>
      {children}
    </RecordPageShell>
  );
}
