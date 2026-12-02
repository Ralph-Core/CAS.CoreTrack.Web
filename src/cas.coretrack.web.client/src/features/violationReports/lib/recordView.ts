/**
 * Pure mapping from an OVR to the record page's signature slots, facts, subtitle and notices, and My records'
 * search. No React.
 */
import type { RecordFact } from "@shared/coretrack/components/FactsStrip";
import type { SignatureEntry } from "@shared/coretrack/lib/recordView";
import { longDate, shortDate } from "@features/scorecards/lib/format";
import type { DropDownDto } from "@shared/types/api.types";
import type { OvrDetailDto, OvrListItemDto, OvrSignatureDto } from "@features/violationReports/types";

/**
 * The team-lead options on the edit page: the picker plus the report's own leads (a kept lead whose title changed
 * is no longer in the picker; the server keeps an unchanged lead).
 *
 * @example
 * withCurrentLeads([{ id: 1, name: "A" }], { teamLeads: [{ employeeId: 7, name: "B" }] }) // → [{ id: 1, name: "A" }, { id: 7, name: "B" }]
 */
export function withCurrentLeads(options: DropDownDto[] | undefined, record: Pick<OvrDetailDto, "teamLeads">): DropDownDto[] | undefined {
  if (!options) return undefined;
  const missing = record.teamLeads
    .filter((lead) => !options.some((o) => o.id === lead.employeeId))
    .map((lead) => ({ id: lead.employeeId, name: lead.name || `#${lead.employeeId}` }));
  return [...options, ...missing];
}

const signed = (signatures: readonly OvrSignatureDto[], role: string) =>
  signatures.find((s) => s.role.toLowerCase() === role.toLowerCase());

function slot(role: string, signature: OvrSignatureDto | undefined, fallbackName?: string | null): SignatureEntry {
  return {
    role,
    label: role,
    signerName: signature ? (signature.signerName ?? fallbackName ?? null) : null,
    signedAt: signature?.signedAt ?? null,
    imageDataUrl: signature?.signature ?? null,
  };
}

/** BR-OVR-004: the two slots, the Supervisor (at create or later) and the Employee (on acknowledgement). */
export function ovrSignatures(record: Pick<OvrDetailDto, "signatures" | "supervisorName" | "employeeName">): SignatureEntry[] {
  return [
    slot("Supervisor", signed(record.signatures, "Supervisor"), record.supervisorName),
    slot("Employee", signed(record.signatures, "Employee"), record.employeeName),
  ];
}

/** The team leads as one line. @example teamLeadNames({ teamLeads: [{ name: "Maria Santos" }, { name: "Jose Ramos" }] }) // → "Maria Santos, Jose Ramos" */
export function teamLeadNames(record: Pick<OvrDetailDto, "teamLeads">): string {
  return record.teamLeads.map((t) => t.name || `#${t.employeeId}`).join(", ");
}

/** The facts strip: who wrote the report, when, and the team leads. */
export function ovrFacts(record: Pick<OvrDetailDto, "supervisorName" | "createdAt" | "teamLeads">): RecordFact[] {
  return [
    { label: "Supervisor", value: record.supervisorName },
    { label: "Report date", value: longDate(record.createdAt) },
    { label: record.teamLeads.length > 1 ? "Team leads" : "Team lead", value: teamLeadNames(record) || null },
  ];
}

/** The header's subtitle: the position and department saved on the report (BR-OVR-005). */
export function ovrSubtitle(record: Pick<OvrDetailDto, "positionTitle" | "departmentName">): string | undefined {
  return [record.positionTitle, record.departmentName].filter(Boolean).join(" · ") || undefined;
}

/** A saved name with its "Please specify" text, as the PDF prints it. @example withSpecifics("Others", "Used phone on floor") // → "Others (Used phone on floor)" */
export function withSpecifics(name: string | null | undefined, specifics: string | null | undefined): string {
  const label = name || "—";
  return specifics?.trim() ? `${label} (${specifics.trim()})` : label;
}

/**
 * The lock banner's second sentence: once the employee has signed only the Supervisor signature can still be added
 * (BR-OVR-004, ruling R10).
 */
export function lockDetail(record: Pick<OvrDetailDto, "isSignedBySupervisor">): string {
  return record.isSignedBySupervisor
    ? "It can no longer be edited."
    : "It can no longer be edited. The supervisor's signature can still be added to complete it.";
}

/**
 * Why the acknowledgement form is not offered, or null when it is (or when the lock banner already says it). The
 * server refuses the same cases (409).
 *
 * @example
 * acknowledgeBlockedReason({ canAcknowledge: false, isSignedByEmployee: false }, false)
 * // → "Only the employee this report is about can acknowledge it."
 */
export function acknowledgeBlockedReason(
  record: Pick<OvrDetailDto, "canAcknowledge" | "isSignedByEmployee">,
  readOnly: boolean,
): string | null {
  if (record.isSignedByEmployee) return null;
  if (readOnly) return "Acknowledging is turned off in this read-only view.";
  return record.canAcknowledge ? null : "Only the employee this report is about can acknowledge it.";
}

/**
 * My records' client-side search: ID, names, position, department, status and the report date as shown.
 *
 * @example
 * filterOvrs(rows, "pend") // → the Pending rows (and any text containing "pend")
 */
export function filterOvrs(rows: readonly OvrListItemDto[], search: string): OvrListItemDto[] {
  const needle = search.trim().toLowerCase();
  if (!needle) return [...rows];
  return rows.filter((row) =>
    [String(row.id), row.employeeName, row.employeePosition, row.departmentName, row.status, row.evaluatorName, shortDate(row.reportDate)]
      .some((text) => text?.toLowerCase().includes(needle)),
  );
}
