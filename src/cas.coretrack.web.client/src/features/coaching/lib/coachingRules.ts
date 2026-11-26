/**
 * Coaching permission strings, paths and the pure rules the pages use to avoid offering buttons the server
 * would refuse. UI convenience only: the server enforces every rule (403 missing permission, 404 out of scope,
 * 409 rule broken on a visible log). The row rules are Scorecard's (BR-SIG-002), with the log's creator in the
 * evaluator's place.
 */
import { generatePath } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import {
  canAcknowledge as canAcknowledgeRecord, canOfferDelete as canOfferDeleteRecord, isRecordAdmin,
} from "@features/scorecards/lib/scorecardRules";

/** Exactly the `[HasPermission]` strings on `CoachingController`. */
export const COACHING_PERMISSIONS = {
  view: "coaching.view",
  create: "coaching.create",
  edit: "coaching.edit",
  delete: "coaching.delete",
  acknowledge: "coaching.acknowledge",
} as const;

export const coachingPath = (id: number) => generatePath(ROUTES.coachingDetail, { id: String(id) });
export const coachingEditPath = (id: number) => generatePath(ROUTES.coachingEdit, { id: String(id) });
export const coachingAcknowledgePath = (id: number) => generatePath(ROUTES.coachingAcknowledge, { id: String(id) });

interface Caller {
  accessTypes: readonly string[];
  me: number | null | undefined;
}

/** The log's creator: `createdBy` on the detail, `supervisorId` (also CreatedBy) on a list row. */
const creatorOf = (row: { supervisorId?: number | null; createdBy?: number | null }) => row.createdBy ?? row.supervisorId ?? 0;

/**
 * BR-CCH-004 / BR-SIG-002: editable while Pending, by a record admin (Admin, OM, BPM) on any log or the
 * supervisor who wrote it, never by the employee it is about. The permission and the read-only view are
 * checked by the caller.
 *
 * @example
 * canOfferEdit({ status: "Pending", employeeId: 5, supervisorId: 9 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → true
 * canOfferEdit({ status: "Pending", employeeId: 5, supervisorId: 7 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → false
 * canOfferEdit({ status: "Completed", employeeId: 5, supervisorId: 9 }, { accessTypes: ["ADMIN"], me: 9 })  // → false
 * canOfferEdit({ status: "Pending", employeeId: 9, supervisorId: 7 }, { accessTypes: ["ADMIN"], me: 9 })    // → false
 */
export function canOfferEdit(
  row: { status: string; employeeId: number; supervisorId?: number | null; createdBy?: number | null; isSignedByEmployee?: boolean },
  caller: Caller,
): boolean {
  if (row.isSignedByEmployee === true || row.status !== "Pending") return false;
  if (caller.me == null || row.employeeId === caller.me) return false;
  return isRecordAdmin(caller.accessTypes) || creatorOf(row) === caller.me;
}

/**
 * BR-CCH-007: record admins delete any log, even Completed; DL, STL and TL their own and only while Pending;
 * nobody one about themselves.
 *
 * @example
 * canOfferDelete({ status: "Completed", employeeId: 5, supervisorId: 9 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → false
 * canOfferDelete({ status: "Completed", employeeId: 5, supervisorId: 7 }, { accessTypes: ["ADMIN"], me: 9 })     // → true
 */
export function canOfferDelete(
  row: { status: string; employeeId: number; supervisorId?: number | null; createdBy?: number | null },
  caller: Caller,
): boolean {
  return canOfferDeleteRecord({ status: row.status, employeeId: row.employeeId, evaluatorId: creatorOf(row) }, caller);
}

/** BR-ACC-002 / BR-CCH-004: only the coached employee, while the log is unsigned. */
export const canAcknowledge = canAcknowledgeRecord;

/**
 * The "Others" text's label, as the old form: "Specify General Coaching" under Follow Through (code FTC),
 * "Please specify" elsewhere (the server's BR-CCH-002 messages follow the same split).
 *
 * @example
 * othersLabel("FTC") // → "Specify General Coaching"
 * othersLabel("PIP") // → "Please specify"
 */
export function othersLabel(categoryCode: string): string {
  return categoryCode.toUpperCase() === "FTC" ? "Specify General Coaching" : "Please specify";
}
