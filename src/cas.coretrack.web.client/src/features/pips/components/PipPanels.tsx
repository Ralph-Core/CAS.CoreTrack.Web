import { CommentBlock, Panel } from "@features/scorecards/components/RecordPanels";
import { longDate } from "@features/scorecards/lib/format";
import { formatWeeks } from "@features/pips/lib/reviewLength";
import { dateRange } from "@features/pips/lib/recordView";
import type { PipDetailDto } from "@features/pips/types";

interface Field {
  label: string;
  value: string | null | undefined;
}

function FieldGrid({ fields }: { fields: readonly Field[] }) {
  return (
    <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-2 lg:grid-cols-3">
      {fields.map((field) => (
        <div key={field.label} className="min-w-0">
          <dt className="text-sm text-muted-foreground">{field.label}</dt>
          <dd className="mt-0.5 text-sm font-semibold break-words">{field.value || "—"}</dd>
        </div>
      ))}
    </dl>
  );
}

/** Employee Information: the employee (position and department as saved, live team) and the L1 / L2 managers. */
export function PipEmployeePanel({ record }: { record: PipDetailDto }) {
  const withPosition = (name?: string | null, position?: string | null) => (name ? (position ? `${name} (${position})` : name) : null);
  return (
    <Panel title="Employee Information">
      <FieldGrid
        fields={[
          { label: "Employee", value: record.employeeName },
          { label: "Position", value: record.positionTitle },
          { label: "Department", value: record.departmentName },
          { label: "Business Unit", value: record.businessUnit },
          { label: "L1 Manager", value: withPosition(record.l1ManagerName, record.l1PositionTitle) },
          { label: "L2 Manager", value: withPosition(record.l2ManagerName, record.l2PositionTitle) },
        ]}
      />
    </Panel>
  );
}

/** PIP Period & Review: the period, its review length (weeks, 2 decimals, as stored), duration and month reviews. */
export function PipPeriodPanel({ record }: { record: PipDetailDto }) {
  return (
    <Panel title="PIP Period & Review">
      <FieldGrid
        fields={[
          { label: "PIP Period", value: dateRange(record.periodStart, record.periodEnd) },
          { label: "Review Length (Weeks)", value: formatWeeks(record.reviewLength) },
          { label: "Duration", value: dateRange(record.durationStart, record.durationEnd) },
          { label: "1st Month Review", value: longDate(record.firstMonthEndReview) },
          { label: "2nd Month Review", value: record.secondMonthEndReview ? longDate(record.secondMonthEndReview) : null },
        ]}
      />
    </Panel>
  );
}

/** Performance Issues, numbered, each as saved (sanitised rich text, shown through RichTextView). */
export function PipIssuesPanel({ record }: { record: PipDetailDto }) {
  return (
    <Panel title="Performance Issues">
      {record.issues.length === 0 ? <p className="text-sm text-muted-foreground">No performance issues.</p> : null}
      {record.issues.map((row, index) => (
        <section key={row.issueId} aria-label={`Performance Issue #${index + 1}`} className="min-w-0 space-y-3">
          <h3 className="text-sm font-semibold">Performance Issue #{index + 1}</h3>
          <CommentBlock label="Performance Issue" text={row.issue} rich />
          <CommentBlock label="Performance Issue Detail" text={row.issueDetails} rich />
        </section>
      ))}
    </Panel>
  );
}
