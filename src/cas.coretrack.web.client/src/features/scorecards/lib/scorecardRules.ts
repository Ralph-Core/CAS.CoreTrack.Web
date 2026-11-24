/**
 * Scorecard permission strings, paths and the pure row rules the pages use to avoid offering
 * buttons the server would refuse. UI convenience only: the server enforces every rule
 * (403 missing permission, 404 out of scope, 409 rule broken on a visible record).
 */
import { generatePath } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { ACCESS_TYPE_CODES } from "@shared/coretrack/lib/accessTypes";

/** Exactly the `[HasPermission]` strings on `ScorecardsController`. */
export const SCORECARD_PERMISSIONS = {
  view: "scorecard.view",
  create: "scorecard.create",
  edit: "scorecard.edit",
  delete: "scorecard.delete",
  acknowledge: "scorecard.acknowledge",
  email: "scorecard.email",
} as const;

export const scorecardPath = (id: number) => generatePath(ROUTES.scorecardDetail, { id: String(id) });
export const scorecardAcknowledgePath = (id: number) => generatePath(ROUTES.scorecardAcknowledge, { id: String(id) });

/** The access types that may delete any scorecard, even a signed one (BR-SIG-002 "record admins"). */
const RECORD_ADMINS: readonly string[] = [
  ACCESS_TYPE_CODES.Admin, ACCESS_TYPE_CODES.OperationsManager, ACCESS_TYPE_CODES.BusinessProcessManager,
];

/** True when one of the effective access types is a record admin (Admin, OM, BPM). */
export function isRecordAdmin(accessTypes: readonly string[]): boolean {
  return accessTypes.some((code) => RECORD_ADMINS.includes(code));
}

/**
 * BR-SIG-002, as the dashboard can tell it: nobody deletes a scorecard about themselves (the server
 * answers 409, admins included); record admins may delete any other row, even Completed; the
 * others only their own (the evaluator is the creator) and only while Pending. `scorecard.delete`
 * is checked separately by the menu.
 *
 * @example
 * canOfferDelete({ status: "Completed", evaluatorId: 7, employeeId: 5 }, { accessTypes: ["ADMIN"], me: 9 })     // → true
 * canOfferDelete({ status: "Pending", evaluatorId: 7, employeeId: 9 }, { accessTypes: ["ADMIN"], me: 9 })       // → false
 * canOfferDelete({ status: "Completed", evaluatorId: 9, employeeId: 5 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → false
 * canOfferDelete({ status: "Pending", evaluatorId: 9, employeeId: 5 }, { accessTypes: ["TEAM_LEAD"], me: 9 })   // → true
 * canOfferDelete({ status: "Pending", evaluatorId: 7, employeeId: 5 }, { accessTypes: ["TEAM_LEAD"], me: 9 })   // → false
 */
export function canOfferDelete(
  row: { status: string; evaluatorId: number; employeeId: number },
  caller: { accessTypes: readonly string[]; me: number | null | undefined },
): boolean {
  if (caller.me != null && row.employeeId === caller.me) return false;
  if (isRecordAdmin(caller.accessTypes)) return true;
  return row.status === "Pending" && caller.me != null && row.evaluatorId === caller.me;
}

/**
 * Only the employee the scorecard is about signs it, and only while it is unsigned (BR-SCR-004,
 * BR-SIG-006). `me` is the caller's HRIS employee id (`verify_token`'s `referenceId`).
 *
 * @example
 * canAcknowledge({ employeeId: 9, status: "Pending" }, 9)   // → true
 * canAcknowledge({ employeeId: 9, status: "Completed" }, 9) // → false
 * canAcknowledge({ employeeId: 7, status: "Pending" }, 9)   // → false
 */
export function canAcknowledge(
  record: { employeeId: number; status: string; isSignedByEmployee?: boolean },
  me: number | null | undefined,
): boolean {
  return me != null && record.employeeId === me && record.status === "Pending" && record.isSignedByEmployee !== true;
}

/** Row-menu label for the status-aware email action (POST /{id}/email). */
export function emailActionLabel(status: string): string {
  return status === "Completed" ? "Resend signed PDF" : "Email to employee";
}

/** Toast after a successful send; the server's wording for each branch (ScorecardDocumentService). */
export function emailSentMessage(status: string): string {
  return status === "Completed"
    ? "The signed scorecard was emailed."
    : "Scorecard sent to the employee for acknowledgement.";
}
