/**
 * PIP permission strings, paths and the row rules the TABLES use. A record page never uses these: it follows the
 * per-viewer flags the detail carries (`canEdit`, `canDelete`, `canAddCheckIn`, `canAcknowledge` on the PIP and on
 * each check-in), which the server computes with the same checks its endpoints run. A list row carries no per-viewer
 * flags (only `hasEmployeeSignature`, for Delete), so its menu offers what the role table allows as far as a row can tell; the server refuses the rest (409) and
 * the menu shows its message. UI convenience only: the server enforces every rule.
 */
import { generatePath } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { isRecordAdmin } from "@features/scorecards/lib/scorecardRules";
import type { PipListItemDto } from "@features/pips/types";

/** Exactly the `[HasPermission]` strings on `PipsController`. */
export const PIP_PERMISSIONS = {
  view: "pip.view",
  create: "pip.create",
  edit: "pip.edit",
  delete: "pip.delete",
  acknowledge: "pip.acknowledge",
} as const;

export const pipPath = (id: number) => generatePath(ROUTES.pipDetail, { id: String(id) });
export const pipEditPath = (id: number) => generatePath(ROUTES.pipEdit, { id: String(id) });
export const pipAcknowledgePath = (id: number) => generatePath(ROUTES.pipAcknowledge, { id: String(id) });

interface Caller {
  accessTypes: readonly string[];
  me: number | null | undefined;
}

/**
 * BR-PIP-005 / ruling R11, on a list row: Admin, OM and BPM, or the PIP's creator (the row's evaluator), never the
 * employee it is about; signed or Completed PIPs too (a new check-in sets it back to Pending).
 *
 * @example
 * canOfferAddCheckIn({ employeeId: 5, evaluatorId: 9 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → true
 * canOfferAddCheckIn({ employeeId: 5, evaluatorId: 7 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → false (another TL)
 * canOfferAddCheckIn({ employeeId: 9, evaluatorId: 7 }, { accessTypes: ["ADMIN"], me: 9 })     // → false (about me)
 */
export function canOfferAddCheckIn(row: Pick<PipListItemDto, "employeeId" | "evaluatorId">, caller: Caller): boolean {
  if (caller.me == null || row.employeeId === caller.me) return false;
  return isRecordAdmin(caller.accessTypes) || row.evaluatorId === caller.me;
}

/**
 * BR-PIP-008 / ruling R12, on a list row: nobody deletes a PIP about themselves; Admin, OM and BPM any other PIP,
 * even signed; DL, STL and TL their own only while `hasEmployeeSignature` is false, i.e. the employee has signed
 * neither the PIP nor any live check-in (the server's delete rule, FR I2).
 *
 * @example
 * canOfferDelete({ hasEmployeeSignature: true, employeeId: 5, evaluatorId: 7 }, { accessTypes: ["ADMIN"], me: 9 })      // → true
 * canOfferDelete({ hasEmployeeSignature: true, employeeId: 5, evaluatorId: 9 }, { accessTypes: ["TEAM_LEAD"], me: 9 })  // → false
 * canOfferDelete({ hasEmployeeSignature: false, employeeId: 5, evaluatorId: 9 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → true
 * canOfferDelete({ hasEmployeeSignature: false, employeeId: 5, evaluatorId: 7 }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → false
 */
export function canOfferDelete(
  row: Pick<PipListItemDto, "hasEmployeeSignature" | "employeeId" | "evaluatorId">,
  caller: Caller,
): boolean {
  if (caller.me == null || row.employeeId === caller.me) return false;
  if (isRecordAdmin(caller.accessTypes)) return true;
  return !row.hasEmployeeSignature && row.evaluatorId === caller.me;
}

/**
 * My records: the employee's own Pending PIP has something to sign (the PIP itself, or a check-in), the same
 * test as Home's awaiting count (ruling R16).
 *
 * @example
 * hasSomethingToSign({ employeeId: 9, status: "Pending" }, 9)   // → true
 * hasSomethingToSign({ employeeId: 9, status: "Completed" }, 9) // → false
 */
export function hasSomethingToSign(row: Pick<PipListItemDto, "employeeId" | "status">, me: number | null | undefined): boolean {
  return me != null && row.employeeId === me && row.status === "Pending";
}
