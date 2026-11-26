/**
 * Pure mapping from a scorecard to the record page's signature slots and facts. No React.
 */
import { formatDateTime, type SignatureEntry } from "@shared/coretrack/lib/recordView";
import type { RecordFact } from "@shared/coretrack/components/FactsStrip";
import type { ScorecardDetailDto, ScorecardSignatureDto } from "@features/scorecards/types";

/** Role words of each slot, as the old pages matched them (constants SIGNATURE_ROLES); case-insensitive. */
const SUPERVISOR_ROLES = ["evaluator", "supervisor"];
const EMPLOYEE_ROLES = ["employee", "conforme", "evaluee"];

function findSignature(signatures: readonly ScorecardSignatureDto[], roles: readonly string[]) {
  return signatures.find((s) => roles.some((role) => s.role.toLowerCase().includes(role)));
}

/**
 * The two slots in signing order: the supervisor (old "Evaluated By") at submit, then the employee
 * (old "Conforme") at acknowledgement. Signing times come from the server only.
 *
 * @example
 * scorecardSignatures({ signatures: [{ role: "supervisor", signerName: "M. Santos", signedAt: "2026-11-20T09:15:00", … }], … })
 * // → [{ role: "supervisor", label: "Supervisor", signerName: "M. Santos", signedAt: "2026-11-20T09:15:00", … },
 * //    { role: "employee", label: "Employee", signerName: null, signedAt: null, imageDataUrl: null }]
 */
export function scorecardSignatures(
  record: Pick<ScorecardDetailDto, "evaluatorName" | "employeeName"> & { signatures: readonly ScorecardSignatureDto[] },
): SignatureEntry[] {
  const supervisor = findSignature(record.signatures, SUPERVISOR_ROLES);
  const employee = findSignature(record.signatures, EMPLOYEE_ROLES);
  return [
    {
      role: "supervisor",
      label: "Supervisor",
      signerName: supervisor ? (supervisor.signerName ?? record.evaluatorName ?? null) : null,
      signedAt: supervisor?.signedAt ?? null,
      imageDataUrl: supervisor?.signature ?? null,
    },
    {
      role: "employee",
      label: "Employee",
      signerName: employee ? (employee.signerName ?? record.employeeName ?? null) : null,
      signedAt: employee?.signedAt ?? null,
      imageDataUrl: employee?.signature ?? null,
    },
  ];
}

/** The facts strip under the header: who evaluated, when it was submitted, and when the report was taken. */
export function scorecardFacts(record: Pick<ScorecardDetailDto, "evaluatorName" | "createdAt" | "snapshotAt">): RecordFact[] {
  return [
    { label: "Evaluated by", value: record.evaluatorName },
    { label: "Submitted", value: formatDateTime(record.createdAt) },
    { label: "Summary Report as of", value: record.snapshotAt ? formatDateTime(record.snapshotAt) : null },
  ];
}

/** The header's subtitle: position and department as copied at submit. */
export function scorecardSubtitle(record: Pick<ScorecardDetailDto, "employeePosition" | "departmentName">): string | undefined {
  return [record.employeePosition, record.departmentName].filter(Boolean).join(" · ") || undefined;
}

/**
 * The route's `:id`, or null when it is not a positive whole number (shown as not found).
 *
 * @example
 * parseRecordId("31")  // → 31
 * parseRecordId("abc") // → null
 * parseRecordId("0")   // → null
 */
export function parseRecordId(value: string | undefined): number | null {
  if (!value || !/^\d+$/.test(value)) return null;
  const id = Number(value);
  return Number.isSafeInteger(id) && id > 0 ? id : null;
}
