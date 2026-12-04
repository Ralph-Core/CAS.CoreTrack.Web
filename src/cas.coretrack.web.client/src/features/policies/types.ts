/**
 * The Policies contract, field for field with `src/CAS.CoreTrack.Application/Features/Policies/PolicyDtos.cs`
 * (camelCase; the server omits null properties, so nullable fields are optional here).
 */
import type { DataTableRequest } from "@shared/types/api.types";

/** Per-employee status (BR-POL-004). The document itself has no Pending / Completed. */
export type PolicyStatus = "Acknowledged" | "Pending";

/** The derived assignment-level label (BR-POL-002): Department over Business Unit over Specific Employees. */
export type PolicyAssignmentLevelLabel = "Department" | "Business Unit" | "Specific Employees";

/** Why Add Employees skipped an id (ruling R9). */
export type PolicySkipReason = "not_found" | "already_acknowledged" | "already_assigned" | "outside_department";

/** The summary's status filter (ruling R10; default all). */
export type PolicySummaryFilter = "all" | "acknowledged" | "pending";

/** POST /api/policies/table: the Plan 02 table shape plus the Department filter. */
export interface PolicyTableRequest extends DataTableRequest {
  departmentId?: number;
}

/** One row of the dashboard table and card view (ruling R10). */
export interface PolicyListItemDto {
  id: number;
  documentName: string;
  assignmentLevel: PolicyAssignmentLevelLabel | string;
  targets: string[];
  required: number;
  acknowledged: number;
  pending: number;
  /** Acknowledged ÷ Required as a whole 0 to 100. */
  progress: number;
  managementSigned: boolean;
  /** False for a migrated document whose file has not been copied yet (preview / download answer 409). */
  fileAvailable: boolean;
  createdAt: string;
  canDelete: boolean;
}

/** One required management signer (ruling R6). */
export interface PolicySignerDto {
  managementRoleId: number;
  roleLabel: string;
  signed: boolean;
  signerName?: string | null;
  signedAt?: string | null;
  canSign: boolean;
}

/** One employee of the document summary (ruling R10). */
export interface PolicyEmployeeStatusDto {
  employeeId: number;
  employeeName?: string | null;
  departmentName?: string | null;
  businessUnit?: string | null;
  status: PolicyStatus | string;
  acknowledgedAt?: string | null;
  isRequired: boolean;
  copySigned: boolean;
  copySignedBy?: string | null;
  copySignedAt?: string | null;
  canSignCopy: boolean;
  canDownload: boolean;
}

/** GET /api/policies/{id}/summary (ruling R10). Figures are over the whole document, not the filtered list. */
export interface PolicySummaryDto {
  documentId: number;
  documentName: string;
  assignmentLevel: PolicyAssignmentLevelLabel | string;
  targets: string[];
  createdAt: string;
  fileAvailable: boolean;
  required: number;
  acknowledged: number;
  pending: number;
  progress: number;
  managementSigned: boolean;
  canAddEmployees: boolean;
  canDelete: boolean;
  signers: PolicySignerDto[];
  employees: PolicyEmployeeStatusDto[];
}

/** GET /api/policies/{id}/summary query. */
export interface PolicySummaryRequest {
  status?: PolicySummaryFilter;
  search?: string;
}

/** GET /api/policies/mine: a live document assigned to me or acknowledged by me. */
export interface PolicyMineItemDto {
  documentId: number;
  documentName: string;
  status: PolicyStatus | string;
  acknowledgedAt?: string | null;
  createdAt: string;
  fileAvailable: boolean;
}

/** GET /api/policies/{id}: the employee page header. */
export interface PolicyDocumentHeaderDto {
  documentId: number;
  documentName: string;
  acknowledgedAt?: string | null;
  isAssigned: boolean;
  canAcknowledge: boolean;
  fileAvailable: boolean;
}

/** GET /api/policies/management-roles: the active signer roles for the upload picker. */
export interface PolicyManagementRoleDto {
  managementRoleId: number;
  roleCode: string;
  roleLabel: string;
  templatePlaceholder: string;
  displayOrder?: number | null;
}

/**
 * POST /api/policies (multipart): the name, the .docx and exactly ONE non-empty target list (BR-POL-002), plus the
 * optional signer roles. `lib/formData.ts` turns it into the form the server binds.
 */
export interface CreatePolicyInput {
  documentName: string;
  departmentIds?: readonly number[];
  businessUnitIds?: readonly number[];
  employeeIds?: readonly number[];
  managementRoleIds?: readonly number[];
  file: File;
}

/** POST /api/policies/{id}/employees answer (old shape, OP§5). */
export interface AddPolicyEmployeesResultDto {
  added: number[];
  skipped: { employeeId: number; reason: PolicySkipReason | string }[];
}

/** POST /api/policies/{id}/management-signatures. */
export interface SignPolicyRequest {
  managementRoleId: number;
  signature: string;
}
