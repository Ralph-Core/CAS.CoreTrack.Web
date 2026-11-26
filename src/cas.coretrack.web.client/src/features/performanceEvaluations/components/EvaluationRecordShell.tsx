import { useMemo, type ReactNode } from "react";
import { RecordPageShell } from "@shared/coretrack/components/RecordPageShell";
import { Sfr3AggregateCard } from "@shared/coretrack/components/sfr3/Sfr3AggregateCard";
import { EmployeeInformationPanel, Panel } from "@features/scorecards/components/RecordPanels";
import { SummaryReportSection } from "@features/scorecards/components/SummaryReportSection";
import { longDate } from "@features/scorecards/lib/format";
import { scorecardFacts, scorecardSignatures, scorecardSubtitle } from "@features/scorecards/lib/recordView";
import { ActionPlanFields } from "@features/performanceEvaluations/components/ActionPlanFields";
import { PerformanceAssessment } from "@features/performanceEvaluations/components/PerformanceAssessment";
import { SummaryFigures } from "@features/performanceEvaluations/components/SummaryFigures";
import { editValuesFrom, sectionsFromDetail } from "@features/performanceEvaluations/lib/assessment";
import type { EvaluationEdit } from "@features/performanceEvaluations/hooks/useEvaluationEditForm";
import type { EvaluationDetailDto } from "@features/performanceEvaluations/types";

interface EvaluationRecordShellProps {
  record: EvaluationDetailDto;
  /** Header buttons (Download, Email). */
  actions?: ReactNode;
  /** The Signatures panel's footer, e.g. the subject's "Acknowledge Evaluation" button. */
  signatureFooter?: ReactNode;
  /**
   * False on the employee's acknowledgement page: no SFR3 card there at all, the Aggregate included
   * (prototype "Employee page"; review focus 4).
   */
  includeSfr3: boolean;
  /** Given while the evaluation is editable: the scores, notes and action plan bind to it. */
  edit?: EvaluationEdit;
  notice?: ReactNode;
  /** Extra content after the panels (the acknowledgement panel, the "Update Scorecard" bar). */
  children?: ReactNode;
}

/**
 * An evaluation on a record page (old View layout, prototype look): Employee Information, Evaluation
 * Summary Report (attendance and SFR3 metrics), then the SFR3 Aggregate card on its own (prototype), then
 * Performance Assessment, Developmental Action Plan, Evaluation Summary, and the Signatures side panel
 * with its timeline. The SFR3 cards follow the record's FROZEN flags, never the department id
 * (BR-PEV-010). The lock banner follows the server's `isSignedByEmployee` (BR-SIG-002).
 */
export function EvaluationRecordShell({
  record, actions, signatureFooter, includeSfr3, edit, notice, children,
}: EvaluationRecordShellProps) {
  const sections = useMemo(() => sectionsFromDetail(record), [record]);
  const saved = useMemo(() => editValuesFrom(record), [record]);
  const savedScore = record.overallScore == null
    ? null
    : { overall: record.overallScore, ratingId: record.ratingId ?? null, label: record.ratingLabel ?? null };
  const score = edit ? edit.score : savedScore;
  const report = record.summaryReport;

  return (
    <RecordPageShell
      person={{ name: record.employeeName || "Employee", subtitle: scorecardSubtitle(record) }}
      recordLabel={`Performance Evaluation #${record.id}`}
      status={record.status}
      actions={actions}
      facts={scorecardFacts(record)}
      locked={record.isSignedByEmployee}
      lockMessage={
        <>
          <span className="font-semibold">This evaluation has been acknowledged by the employee.</span>{" "}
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
        <SummaryReportSection report={report} includeSfr3={includeSfr3} includeAggregate={false} />
      </Panel>
      {includeSfr3 && report.showSfr3Aggregates ? <Sfr3AggregateCard rows={report.sfr3Aggregates} /> : null}
      <Panel title="Performance Assessment">
        <PerformanceAssessment
          sections={sections} bands={record.ratingBands} responses={edit ? edit.responses : saved.responses} score={score}
          register={edit?.form.register} error={edit?.form.formState.errors.responses} disabled={edit?.isSaving}
        />
      </Panel>
      <Panel title="Developmental Action Plan">
        <ActionPlanFields control={edit?.form.control} values={record} />
      </Panel>
      <Panel title="Evaluation Summary">
        <SummaryFigures overall={score?.overall} label={score?.label} date={longDate(record.evaluationDate)} />
      </Panel>
      {children}
    </RecordPageShell>
  );
}
