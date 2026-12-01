/**
 * Policies permission strings, paths and the small pure rules the pages share. UI convenience only: the server
 * decides reach (404), rules (409) and permissions (403) on every call.
 */
import { generatePath } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import type { StatusTone } from "@shared/coretrack/lib/status";
import type { PolicySkipReason, PolicySummaryFilter } from "@features/policies/types";

/** Exactly the `[HasPermission]` strings on `PoliciesController`. */
export const POLICY_PERMISSIONS = {
  view: "policy.view",
  create: "policy.create",
  edit: "policy.edit",
  delete: "policy.delete",
  sign: "policy.sign",
  acknowledge: "policy.acknowledge",
} as const;

export const policyDocumentPath = (id: number) => generatePath(ROUTES.policyDocument, { id: String(id) });
export const policySummaryPath = (id: number, status?: PolicySummaryFilter) => {
  const path = generatePath(ROUTES.policySummary, { id: String(id) });
  return status && status !== "all" ? `${path}?status=${status}` : path;
};

/** The summary filter's choices, in the order shown (default All, BR-POL-004). */
export const SUMMARY_FILTERS: readonly { value: PolicySummaryFilter; label: string }[] = [
  { value: "all", label: "All" },
  { value: "acknowledged", label: "Acknowledged" },
  { value: "pending", label: "Pending" },
];

/**
 * The filter in a URL's `status` parameter; anything else is All.
 *
 * @example
 * parseSummaryFilter("pending") // → "pending"
 * parseSummaryFilter("PENDING") // → "pending"
 * parseSummaryFilter("x")       // → "all"
 * parseSummaryFilter(null)      // → "all"
 */
export function parseSummaryFilter(value: string | null | undefined): PolicySummaryFilter {
  const lower = value?.trim().toLowerCase();
  return lower === "acknowledged" || lower === "pending" ? lower : "all";
}

/** The summary's name search limit: the server refuses a longer one with 400 (PolicySummaryRequestValidator). */
export const SUMMARY_SEARCH_MAX_LENGTH = 200;

/**
 * The search as typed, cut at {@link SUMMARY_SEARCH_MAX_LENGTH} so a long paste never turns the page into a 400.
 *
 * @example
 * capSummarySearch("ana") // → "ana"
 * capSummarySearch("x".repeat(250)).length // → 200
 */
export function capSummarySearch(value: string): string {
  return value.length > SUMMARY_SEARCH_MAX_LENGTH ? value.slice(0, SUMMARY_SEARCH_MAX_LENGTH) : value;
}

/** Acknowledged green, Pending amber (the siblings' Completed / Pending colours). */
export function policyStatusTone(status: string): StatusTone {
  const lower = status.trim().toLowerCase();
  if (lower === "acknowledged") return "success";
  return lower === "pending" ? "warning" : "neutral";
}

const SKIP_WORDS: Record<PolicySkipReason, string> = {
  not_found: "not found or no longer active",
  already_acknowledged: "already acknowledged",
  already_assigned: "already assigned",
  outside_department: "outside your department",
};

/**
 * A skipped id's reason in words (ruling R9); an unknown code is shown as the server sent it.
 *
 * @example
 * skipReasonWords("already_assigned")   // → "already assigned"
 * skipReasonWords("outside_department") // → "outside your department"
 * skipReasonWords("something_new")      // → "something new"
 */
export function skipReasonWords(reason: string): string {
  return SKIP_WORDS[reason as PolicySkipReason] ?? reason.replace(/_/g, " ");
}

export interface SkippedLine {
  employeeId: number;
  name: string;
  reason: string;
}

/**
 * The Add Employee answer as lines a person reads: who was skipped and why, by name when the picker knew them.
 *
 * @example
 * skippedLines([{ employeeId: 5, reason: "already_assigned" }], new Map([[5, "Ana Reyes"]]))
 * // → [{ employeeId: 5, name: "Ana Reyes", reason: "already assigned" }]
 * skippedLines([{ employeeId: 9, reason: "not_found" }], new Map())
 * // → [{ employeeId: 9, name: "Employee #9", reason: "not found or no longer active" }]
 */
export function skippedLines(
  skipped: readonly { employeeId: number; reason: string }[],
  names: ReadonlyMap<number, string>,
): SkippedLine[] {
  return skipped.map((s) => ({
    employeeId: s.employeeId,
    name: names.get(s.employeeId) ?? `Employee #${s.employeeId}`,
    reason: skipReasonWords(s.reason),
  }));
}

/**
 * The Add Employee result summary, in the server's words (PolicyMessages.EmployeesAdded / NoEmployeesAdded).
 *
 * @example
 * addedSummary(2, 1) // → "2 employee(s) added successfully. 1 skipped."
 * addedSummary(0, 3) // → "No new employees were added. 3 skipped."
 * addedSummary(1, 0) // → "1 employee(s) added successfully."
 */
export function addedSummary(added: number, skipped: number): string {
  const head = added > 0 ? `${added} employee(s) added successfully.` : "No new employees were added.";
  return skipped > 0 ? `${head} ${skipped} skipped.` : head;
}

/**
 * The card's progress caption counts (ruling R10).
 *
 * @example
 * progressLabels({ acknowledged: 3, pending: 1 }) // → ["3 Acknowledged", "1 Pending"]
 */
export function progressLabels(row: { acknowledged: number; pending: number }): [string, string] {
  return [`${row.acknowledged} Acknowledged`, `${row.pending} Pending`];
}

export type PolicyViewMode = "cards" | "table";

/** The old portal's key, per viewer (each signed-in user keeps their own choice). */
export const viewModeKey = (viewer: number | string | null | undefined) => `policy:view-mode:${viewer ?? "anonymous"}`;

/**
 * The stored view choice; cards (the prototype's default) for anything else.
 *
 * @example
 * parseViewMode("table") // → "table"
 * parseViewMode(null)    // → "cards"
 */
export function parseViewMode(value: string | null | undefined): PolicyViewMode {
  return value === "table" ? "table" : "cards";
}

/**
 * The delete confirmation (ruling R8): honest about a soft delete, never "permanently" (fixes OP§7).
 *
 * @example
 * deleteWording("Code of Conduct").title // → "Delete Document Policy?"
 */
export function deleteWording(documentName: string) {
  return {
    title: "Delete Document Policy?",
    description: `“${documentName}” will be removed and will no longer be available. Its acknowledgements and signatures are kept on record.`,
    confirmLabel: "Yes, Delete it!",
  };
}

/**
 * My Records' client-side search: the document name and the status.
 *
 * @example
 * filterMine([{ documentName: "Code of Conduct", status: "Pending" }], "code")  // → that row
 * filterMine([{ documentName: "Code of Conduct", status: "Pending" }], "ackno") // → []
 * filterMine(rows, "  ")                                                         // → rows
 */
export function filterMine<T extends { documentName: string; status: string }>(rows: readonly T[], search: string): T[] {
  const needle = search.trim().toLowerCase();
  if (!needle) return [...rows];
  return rows.filter((row) => row.documentName.toLowerCase().includes(needle) || row.status.toLowerCase().includes(needle));
}
