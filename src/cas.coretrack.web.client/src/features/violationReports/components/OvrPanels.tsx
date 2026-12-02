import { CommentBlock, Panel } from "@features/scorecards/components/RecordPanels";
import { longDate } from "@features/scorecards/lib/format";
import { teamLeadNames, withSpecifics } from "@features/violationReports/lib/recordView";
import { EMPLOYEE_COMMENTS_FIELD, WRITE_UP_FIELDS } from "@features/violationReports/lib/messages";
import type { OvrDetailDto } from "@features/violationReports/types";

function FieldGrid({ fields }: { fields: readonly { label: string; value: string | null | undefined }[] }) {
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

/** Employee Information: the names saved on the report (BR-OVR-005) and the team leads. */
export function OvrEmployeePanel({ record }: { record: OvrDetailDto }) {
  return (
    <Panel title="Employee Information">
      <FieldGrid
        fields={[
          { label: "Employee Name", value: record.employeeName },
          { label: "Position", value: record.positionTitle },
          { label: "Department", value: record.departmentName },
          { label: record.teamLeads.length > 1 ? "Team Leads" : "Team Lead Name", value: teamLeadNames(record) },
          { label: "Supervisor", value: record.supervisorName },
          { label: "Report Date", value: longDate(record.createdAt) },
        ]}
      />
    </Panel>
  );
}

function NameList({ label, names }: { label: string; names: readonly string[] }) {
  return (
    <div className="min-w-0 space-y-1.5">
      <p className="text-sm text-muted-foreground">{label}</p>
      {names.length === 0 ? (
        <p className="text-sm font-semibold">—</p>
      ) : (
        <ul className="list-disc space-y-0.5 pl-5 text-sm font-semibold break-words">
          {names.map((name, index) => <li key={`${index}-${name}`}>{name}</li>)}
        </ul>
      )}
    </div>
  );
}

/** Violation Details: the ticks as saved, "Others" with its text in brackets (BR-OVR-002), policy violations by level. */
export function OvrViolationPanel({ record }: { record: OvrDetailDto }) {
  const levels = record.offenseLevels.map((level) => ({
    ...level,
    items: record.offenseItems.filter((i) => i.offenseLevelId === level.offenseLevelId).map((i) => withSpecifics(i.offenseName, i.specifics)),
  }));
  return (
    <Panel title="Violation Details">
      <div className="grid gap-x-6 gap-y-4 sm:grid-cols-2">
        <NameList label="Violation" names={record.violations.map((v) => withSpecifics(v.violationName, v.specifics))} />
        <NameList label="Offense Level" names={record.offenseLevels.map((l) => l.offenseLevelName || `#${l.offenseLevelId}`)} />
        {levels.map((level) => (
          <NameList key={level.offenseLevelId} label={`Policy Violation (${level.offenseLevelName ?? "level"})`} names={level.items} />
        ))}
        <NameList label="Sanction" names={record.sanctions.map((s) => s.sanctionName || `#${s.sanctionTypeId}`)} />
      </div>
    </Panel>
  );
}

/** The four write-ups (BR-OVR-003) and the employee's own comments (BR-OVR-004), shown through RichTextView. */
export function OvrWriteUpsPanel({ record }: { record: OvrDetailDto }) {
  return (
    <Panel title="Summaries">
      {WRITE_UP_FIELDS.map((spec) => <CommentBlock key={spec.name} label={spec.label} text={record[spec.name]} rich />)}
      {record.isSignedByEmployee || record.employeeCommentsCommitments ? (
        <CommentBlock label={EMPLOYEE_COMMENTS_FIELD.label} text={record.employeeCommentsCommitments} rich />
      ) : null}
    </Panel>
  );
}
