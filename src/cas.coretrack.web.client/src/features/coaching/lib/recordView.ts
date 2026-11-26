/**
 * Pure mapping from a coaching log to the record page's signature slots, facts and subtitle, and My records'
 * search. No React.
 */
import type { RecordFact } from "@shared/coretrack/components/FactsStrip";
import type { SignatureEntry } from "@shared/coretrack/lib/recordView";
import { longDate, shortDate } from "@features/scorecards/lib/format";
import { scorecardSignatures } from "@features/scorecards/lib/recordView";
import type { CoachingDetailDto, CoachingListItemDto } from "@features/coaching/types";

/**
 * The two slots in signing order: the supervisor at save, the employee at acknowledgement (Scorecard's role
 * matching; the creator is the supervisor).
 */
export function coachingSignatures(record: Pick<CoachingDetailDto, "supervisorName" | "employeeName" | "signatures">): SignatureEntry[] {
  return scorecardSignatures({ evaluatorName: record.supervisorName, employeeName: record.employeeName, signatures: record.signatures });
}

/** The facts strip: who coached, the coaching date (the save date, BR-CCH-003) and the saved department. */
export function coachingFacts(record: Pick<CoachingDetailDto, "supervisorName" | "coachingDate" | "departmentName">): RecordFact[] {
  return [
    { label: "Coached by", value: record.supervisorName },
    { label: "Coaching date", value: longDate(record.coachingDate) },
    { label: "Department", value: record.departmentName },
  ];
}

/** The header's subtitle: live position and the saved department. */
export function coachingSubtitle(record: Pick<CoachingDetailDto, "employeePosition" | "departmentName">): string | undefined {
  return [record.employeePosition, record.departmentName].filter(Boolean).join(" · ") || undefined;
}

/**
 * The old dashboard's "Coaching Actions": the ticked categories' names.
 *
 * @example
 * coachingActions({ categories: ["Follow Through Coaching", "Ops PIP Coaching"] }) // → "Follow Through Coaching, Ops PIP Coaching"
 */
export function coachingActions(row: Pick<CoachingListItemDto, "categories">): string {
  return row.categories.join(", ");
}

/**
 * My records' client-side search: ID, names, position, department, coaching actions, status and the date as shown.
 *
 * @example
 * filterCoaching(rows, "pend") // → the Pending rows (and any text containing "pend")
 * filterCoaching(rows, "  ")   // → rows
 */
export function filterCoaching(rows: readonly CoachingListItemDto[], search: string): CoachingListItemDto[] {
  const needle = search.trim().toLowerCase();
  if (!needle) return [...rows];
  return rows.filter((row) =>
    [
      String(row.id), row.employeeName, row.employeePosition, row.supervisorName, row.departmentName, row.status,
      coachingActions(row), shortDate(row.coachingDate),
    ].some((text) => text?.toLowerCase().includes(needle)),
  );
}
