/**
 * OVR permission strings, paths and the row rules the TABLES use. A record page never uses these: it follows the
 * per-viewer flags the detail carries (`canEdit`, `canDelete`, `canAcknowledge`, `canSupervisorSign`), which the
 * server computes with the same checks its endpoints run. A list row carries no per-viewer flags, so its menu offers
 * what the role table allows as far as a row can tell; the server refuses the rest (409) and the menu shows its
 * message. UI convenience only: the server enforces every rule.
 */
import { generatePath } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { isRecordAdmin } from "@features/scorecards/lib/scorecardRules";
import type { OvrListItemDto } from "@features/violationReports/types";

/** Exactly the `[HasPermission]` strings on `ViolationReportsController` (`OvrPermissions`). */
export const OVR_PERMISSIONS = {
  view: "ovr.view",
  create: "ovr.create",
  edit: "ovr.edit",
  delete: "ovr.delete",
  acknowledge: "ovr.acknowledge",
} as const;

export const ovrPath = (id: number) => generatePath(ROUTES.violationReportDetail, { id: String(id) });
export const ovrEditPath = (id: number) => generatePath(ROUTES.violationReportEdit, { id: String(id) });
export const ovrAcknowledgePath = (id: number) => generatePath(ROUTES.violationReportAcknowledge, { id: String(id) });

interface Caller {
  accessTypes: readonly string[];
  me: number | null | undefined;
}

type Row = Pick<OvrListItemDto, "employeeId" | "evaluatorId" | "hasEmployeeSignature">;

/**
 * BR-SIG-002 on a list row: never a report about me; Admin, OM and BPM any other report, DL/STL/TL their own; only
 * until the employee signs.
 *
 * @example
 * canOfferEdit({ employeeId: 5, evaluatorId: 9, hasEmployeeSignature: false }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → true
 * canOfferEdit({ employeeId: 5, evaluatorId: 9, hasEmployeeSignature: true }, { accessTypes: ["ADMIN"], me: 9 })      // → false
 */
export function canOfferEdit(row: Row, caller: Caller): boolean {
  if (caller.me == null || row.employeeId === caller.me || row.hasEmployeeSignature) return false;
  return isRecordAdmin(caller.accessTypes) || row.evaluatorId === caller.me;
}

/**
 * BR-OVR-007 on a list row: never a report about me; Admin, OM and BPM any other report, even signed; DL/STL/TL
 * their own only while the employee has not signed.
 *
 * @example
 * canOfferDelete({ employeeId: 5, evaluatorId: 7, hasEmployeeSignature: true }, { accessTypes: ["ADMIN"], me: 9 })      // → true
 * canOfferDelete({ employeeId: 5, evaluatorId: 9, hasEmployeeSignature: true }, { accessTypes: ["TEAM_LEAD"], me: 9 })  // → false
 * canOfferDelete({ employeeId: 5, evaluatorId: 9, hasEmployeeSignature: false }, { accessTypes: ["TEAM_LEAD"], me: 9 }) // → true
 */
export function canOfferDelete(row: Row, caller: Caller): boolean {
  if (caller.me == null || row.employeeId === caller.me) return false;
  if (isRecordAdmin(caller.accessTypes)) return true;
  return !row.hasEmployeeSignature && row.evaluatorId === caller.me;
}

/**
 * My records: the report is about me and I have not signed it yet (BR-OVR-004: the employee signs whether or not the
 * supervisor has; the report stays Pending until both have).
 *
 * @example
 * waitsForMySignature({ employeeId: 9, hasEmployeeSignature: false }, 9) // → true
 * waitsForMySignature({ employeeId: 9, hasEmployeeSignature: true }, 9)  // → false
 */
export function waitsForMySignature(row: Pick<OvrListItemDto, "employeeId" | "hasEmployeeSignature">, me: number | null | undefined): boolean {
  return me != null && row.employeeId === me && !row.hasEmployeeSignature;
}
