import { useId, type ReactNode } from "react";
import { RichTextView } from "@shared/coretrack/components/RichTextView";
import { cn } from "@shared/lib/cn";
import { longDate, periodLong } from "@features/scorecards/lib/format";
import type { ScorecardDetailDto } from "@features/scorecards/types";

/** A content panel of a record page: heading, then its content. */
export function Panel({ title, children, className }: { title: string; children: ReactNode; className?: string }) {
  const titleId = useId();
  return (
    <section
      aria-labelledby={titleId}
      className={cn("min-w-0 space-y-4 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10 sm:p-5", className)}
    >
      <h2 id={titleId} className="text-base font-semibold">{title}</h2>
      {children}
    </section>
  );
}

/** The fields the panel shows; a Scorecard and a Performance Evaluation detail both carry them. */
export type EmployeeInformationRecord = Pick<
  ScorecardDetailDto,
  "employeeName" | "employeePosition" | "departmentName" | "businessUnit" | "evaluationDate" | "periodStartDate" | "periodEndDate"
>;

/**
 * Employee Information on the detail and acknowledgement pages: the old View page's fields in its
 * order (Employee, Position, Department, Evaluation Date, Evaluation Period), plus the live
 * Business Unit the detail DTO now carries. Position and department are the values copied at submit.
 */
export function EmployeeInformationPanel({ record }: { record: EmployeeInformationRecord }) {
  const fields: { label: string; value: string | null | undefined }[] = [
    { label: "Employee", value: record.employeeName },
    { label: "Position", value: record.employeePosition },
    { label: "Department", value: record.departmentName },
    { label: "Business Unit", value: record.businessUnit },
    { label: "Evaluation Date", value: longDate(record.evaluationDate) },
    { label: "Evaluation Period", value: periodLong(record.periodStartDate, record.periodEndDate) },
  ];
  return (
    <Panel title="Employee Information">
      <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-2 lg:grid-cols-3">
        {fields.map((field) => (
          <div key={field.label} className="min-w-0">
            <dt className="text-sm text-muted-foreground">{field.label}</dt>
            <dd className="mt-0.5 text-sm font-semibold break-words">{field.value || "—"}</dd>
          </div>
        ))}
      </dl>
    </Panel>
  );
}

/**
 * One read-only comment (old: uppercase label over a grey, pre-wrapped block). `rich` (Supervisor Comments,
 * BR-SCR-007) shows the stored HTML through `RichTextView`, which sanitises it; legacy plain text keeps its lines.
 */
export function CommentBlock({ label, text, rich = false }: { label: string; text: string | null | undefined; rich?: boolean }) {
  return (
    <div className="min-w-0 space-y-1.5">
      <p className="text-sm font-medium">{label}</p>
      {rich ? (
        <RichTextView value={text} className="rounded-lg bg-muted px-4 py-3" />
      ) : (
        <p className="rounded-lg bg-muted px-4 py-3 text-sm whitespace-pre-wrap">{text?.trim() ? text : "—"}</p>
      )}
    </div>
  );
}
