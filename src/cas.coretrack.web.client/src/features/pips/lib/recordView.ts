/**
 * Pure mapping from a PIP to the record page's signature slots, facts and subtitle, a check-in's signature slots
 * and state, and My records' search. No React.
 */
import type { RecordFact } from "@shared/coretrack/components/FactsStrip";
import type { SignatureEntry } from "@shared/coretrack/lib/recordView";
import { longDate, shortDate } from "@features/scorecards/lib/format";
import { formatWeeks } from "@features/pips/lib/reviewLength";
import type { PipCheckInDto, PipDetailDto, PipListItemDto, PipSignatureDto } from "@features/pips/types";

/** The signature with this role; roles are spelled as the CHECK constraints, matched case-insensitively. */
const signed = (signatures: readonly PipSignatureDto[], role: string) =>
  signatures.find((s) => s.role.toLowerCase() === role.toLowerCase());

function slot(role: string, label: string, signature: PipSignatureDto | undefined, fallbackName?: string | null): SignatureEntry {
  return {
    role,
    label,
    signerName: signature ? (signature.signerName ?? fallbackName ?? null) : null,
    signedAt: signature?.signedAt ?? null,
    imageDataUrl: signature?.signature ?? null,
  };
}

/** The PIP's two slots in signing order: the supervisor at submit, the employee on acknowledgement. */
export function pipSignatures(record: Pick<PipDetailDto, "signatures" | "supervisorName" | "employeeName">): SignatureEntry[] {
  return [
    slot("Supervisor", "Supervisor", signed(record.signatures, "Supervisor"), record.supervisorName),
    slot("Employee", "Employee", signed(record.signatures, "Employee"), record.employeeName),
  ];
}

/** A check-in's two slots (BR-PIP-006): the Manager / Team Leader at save, then the employee. */
export function checkInSignatures(checkIn: Pick<PipCheckInDto, "signatures" | "managerName">, employeeName?: string | null): SignatureEntry[] {
  return [
    slot("Manager", "Manager / Team Leader", signed(checkIn.signatures, "Manager"), checkIn.managerName),
    slot("Employee", "Employee", signed(checkIn.signatures, "Employee"), employeeName),
  ];
}

/** A date range as the record pages show it. @example dateRange("2026-12-01", "2026-12-14") // → "December 01, 2026 - December 14, 2026" */
export function dateRange(start: string | null | undefined, end: string | null | undefined): string {
  return `${longDate(start)} - ${longDate(end)}`;
}

/** The facts strip: who wrote the PIP, the period and its review length. */
export function pipFacts(record: Pick<PipDetailDto, "supervisorName" | "periodStart" | "periodEnd" | "reviewLength">): RecordFact[] {
  return [
    { label: "Supervisor", value: record.supervisorName },
    { label: "PIP period", value: dateRange(record.periodStart, record.periodEnd) },
    { label: "Review length", value: `${formatWeeks(record.reviewLength)} weeks` },
  ];
}

/** The header's subtitle: the position and department saved on the PIP. */
export function pipSubtitle(record: Pick<PipDetailDto, "positionTitle" | "departmentName">): string | undefined {
  return [record.positionTitle, record.departmentName].filter(Boolean).join(" · ") || undefined;
}

/**
 * How many live check-ins still wait for the employee's signature (BR-PIP-004: the PIP stays Pending until none).
 *
 * @example
 * unsignedCheckIns({ checkIns: [{ isSignedByEmployee: true }, { isSignedByEmployee: false }] }) // → 1
 */
export function unsignedCheckIns(record: Pick<PipDetailDto, "checkIns">): number {
  return record.checkIns.filter((c) => !c.isSignedByEmployee).length;
}

/**
 * The acknowledgement page's notice: what is left to sign, from the server's flags for this viewer. The server
 * refuses every other case (409).
 *
 * @example
 * signingNotice({ canAcknowledge: true, checkIns: [{ canAcknowledge: true }], status: "Pending" }, false)
 * // → "Read the PIP below, then sign it and each weekly check-in waiting for your signature (1)."
 */
export function signingNotice(
  record: Pick<PipDetailDto, "canAcknowledge" | "checkIns" | "status">,
  readOnly: boolean,
): string {
  if (readOnly) return "Signing is turned off in this read-only view.";
  const checkIns = record.checkIns.filter((c) => c.canAcknowledge).length;
  if (record.canAcknowledge && checkIns > 0) {
    return `Read the PIP below, then sign it and each weekly check-in waiting for your signature (${checkIns}).`;
  }
  if (record.canAcknowledge) return "Read the PIP below, then sign it with Sign PIP.";
  if (checkIns > 0) return `Read each weekly check-in waiting for your signature (${checkIns}) and sign it.`;
  return record.status === "Completed"
    ? "This PIP and all its weekly check-ins are signed."
    : "There is nothing for you to sign on this PIP. Only the employee it is about signs it.";
}

/**
 * My records' client-side search: ID, names, position, department, status and the report date as shown.
 *
 * @example
 * filterPips(rows, "pend") // → the Pending rows (and any text containing "pend")
 * filterPips(rows, "  ")   // → rows
 */
export function filterPips(rows: readonly PipListItemDto[], search: string): PipListItemDto[] {
  const needle = search.trim().toLowerCase();
  if (!needle) return [...rows];
  return rows.filter((row) =>
    [String(row.id), row.employeeName, row.employeePosition, row.departmentName, row.status, row.evaluatorName, shortDate(row.reportDate)]
      .some((text) => text?.toLowerCase().includes(needle)),
  );
}
