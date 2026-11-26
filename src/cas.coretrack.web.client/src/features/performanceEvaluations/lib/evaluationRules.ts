/**
 * Performance Evaluation permission strings, paths and the pure rules the pages use to avoid offering
 * buttons the server would refuse. UI convenience only: the server enforces every rule (403 missing
 * permission, 404 out of scope, 409 rule broken on a visible record or HR's view-only reach).
 * The row rules shared with Scorecard (BR-SIG-002 delete, the subject signs) are Scorecard's, reused.
 */
import { generatePath } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import type { StatusTone } from "@shared/coretrack/lib/status";
import { isRecordAdmin } from "@features/scorecards/lib/scorecardRules";

export { canAcknowledge, canOfferDelete } from "@features/scorecards/lib/scorecardRules";

/** Exactly the `[HasPermission]` strings on `PerformanceEvaluationsController`. */
export const EVALUATION_PERMISSIONS = {
  view: "performanceevaluation.view",
  create: "performanceevaluation.create",
  edit: "performanceevaluation.edit",
  delete: "performanceevaluation.delete",
  acknowledge: "performanceevaluation.acknowledge",
  email: "performanceevaluation.email",
} as const;

export const evaluationPath = (id: number) => generatePath(ROUTES.performanceEvaluationDetail, { id: String(id) });
export const evaluationAcknowledgePath = (id: number) =>
  generatePath(ROUTES.performanceEvaluationAcknowledge, { id: String(id) });

/**
 * BR-SIG-002, as the detail page can tell it: editable until the employee signs, by a record admin
 * (Admin, OM, BPM) or the evaluator who created it, never by the employee it is about. The edit
 * permission and the read-only view (HR, Admin preview) are checked by the caller.
 *
 * @example
 * canOfferEdit({ status: "Pending", isSignedByEmployee: false, evaluatorId: 9, employeeId: 5 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → true
 * canOfferEdit({ status: "Pending", isSignedByEmployee: false, evaluatorId: 7, employeeId: 5 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → false
 * canOfferEdit({ status: "Completed", isSignedByEmployee: true, evaluatorId: 9, employeeId: 5 }, { accessTypes: ["ADMIN"], me: 9 })    // → false
 * canOfferEdit({ status: "Pending", isSignedByEmployee: false, evaluatorId: 7, employeeId: 9 }, { accessTypes: ["ADMIN"], me: 9 })     // → false
 */
export function canOfferEdit(
  record: { status: string; isSignedByEmployee: boolean; evaluatorId: number; employeeId: number; createdBy?: number | null },
  caller: { accessTypes: readonly string[]; me: number | null | undefined },
): boolean {
  if (record.isSignedByEmployee || record.status !== "Pending") return false;
  if (caller.me == null || record.employeeId === caller.me) return false;
  if (isRecordAdmin(caller.accessTypes)) return true;
  return (record.createdBy ?? record.evaluatorId) === caller.me;
}

/**
 * `POST /{id}/email` is checked as the supervisor signer (task 4b, deviation 1), so the employee the
 * evaluation is about is refused (409) even with the email permission; the action is not offered to them.
 *
 * @example
 * canEmailAbout({ employeeId: 9 }, 9) // → false
 * canEmailAbout({ employeeId: 5 }, 9) // → true
 */
export function canEmailAbout(record: { employeeId: number }, me: number | null | undefined): boolean {
  return me == null || record.employeeId !== me;
}

/** Row-menu and button label for the status-aware email action (POST /{id}/email). */
export function emailActionLabel(status: string): string {
  return status === "Completed" ? "Resend signed PDF" : "Email to employee";
}

/** Toast after a successful send; the server's wording for each branch (EvaluationDocumentService). */
export function emailSentMessage(status: string): string {
  return status === "Completed"
    ? "The signed performance evaluation was emailed."
    : "Performance evaluation sent to the employee for acknowledgement.";
}

/**
 * The Remarks badge colour, as the old dashboard's `getRemarksVariant`: Outstanding and Exceeds green,
 * Meets neutral, Needs Improvement/Marginal amber, Unsatisfactory red. Matches both the old upper-case
 * labels and the short ones.
 *
 * @example
 * ratingTone("EXCEEDS EXPECTATIONS")        // → "success"
 * ratingTone("Needs Improvement/Marginal")  // → "warning"
 * ratingTone("Unsatisfactory")              // → "danger"
 */
export function ratingTone(label: string | null | undefined): StatusTone {
  const text = (label ?? "").trim().toLowerCase();
  if (text === "outstanding" || text.includes("exceeds")) return "success";
  if (text.includes("meets")) return "neutral";
  if (text.includes("unsatisfactory")) return "danger";
  return "warning";
}
