/**
 * Mirrors the OVR DTOs in `CAS.CoreTrack.Application/Features/Ovr/OvrDtos.cs` field for field (JSON is camelCase).
 * The server omits null properties, so every `string?` / `int?` there is optional.
 *
 * Wire format: `DateTime` is Manila wall-clock time without an offset (ADR 0009).
 */
import type { DataTableRequest } from "@shared/types/api.types";

/** Stored status (BR-OVR-004: Completed only with both the Employee and the Supervisor signature). */
export type OvrStatus = "Pending" | "Completed";

/** One row of the table and of "My records" (`OvrListItemDto`). Names are the ones saved on the report. */
export interface OvrListItemDto {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  employeePosition?: string | null;
  departmentName?: string | null;
  /** "Report Date": the save date (CreatedAt). */
  reportDate: string;
  /** Typed as string so an unknown status from a newer server still renders. */
  status: OvrStatus | (string & {});
  /** "Supervisor": who wrote the report (CreatedBy). */
  evaluatorId?: number | null;
  evaluatorName?: string | null;
  /** BR-OVR-007: a DL/STL/TL creator may delete only while this is false. */
  hasEmployeeSignature: boolean;
  hasSupervisorSignature: boolean;
}

/** `OvrPersonDto`: a team lead on the report, live name. */
export interface OvrPersonDto {
  employeeId: number;
  name?: string | null;
}

/** `OvrViolationRecordDto`. */
export interface OvrViolationRecordDto {
  violationTypeId: number;
  violationName?: string | null;
  specifics?: string | null;
}

/** `OvrOffenseLevelRecordDto`: derived from the ticked policy violations. */
export interface OvrOffenseLevelRecordDto {
  offenseLevelId: number;
  offenseLevelName?: string | null;
}

/** `OvrOffenseRecordDto`: a ticked policy violation. */
export interface OvrOffenseRecordDto {
  offenseItemId: number;
  offenseName?: string | null;
  offenseLevelId?: number | null;
  offenseLevelName?: string | null;
  specifics?: string | null;
}

/** `OvrSanctionRecordDto`. */
export interface OvrSanctionRecordDto {
  sanctionTypeId: number;
  sanctionName?: string | null;
}

/** `OvrSignatureDto`: role 'Supervisor' or 'Employee'. */
export interface OvrSignatureDto {
  role: string;
  signedByEmployeeId?: number | null;
  signerName?: string | null;
  /** D5 PNG data URL. */
  signature: string;
  signedAt: string;
}

/** `OvrDetailDto`: the detail, acknowledgement and edit pages. */
export interface OvrDetailDto {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  positionTitle?: string | null;
  departmentId?: number | null;
  departmentName?: string | null;
  teamLeads: OvrPersonDto[];
  violations: OvrViolationRecordDto[];
  offenseLevels: OvrOffenseLevelRecordDto[];
  offenseItems: OvrOffenseRecordDto[];
  sanctions: OvrSanctionRecordDto[];
  discussionSummary?: string | null;
  violationSummary?: string | null;
  supervisorCommentsCommitments?: string | null;
  additionalNotes?: string | null;
  employeeCommentsCommitments?: string | null;
  status: OvrStatus | (string & {});
  /** The employee has signed: the form fields are locked (BR-SIG-002). */
  isSignedByEmployee: boolean;
  isSignedBySupervisor: boolean;
  supervisorId?: number | null;
  supervisorName?: string | null;
  createdAt: string;
  createdBy?: number | null;
  /** Sent back by the acknowledgement; a report changed since answers 409 (BR-SIG-008). */
  version: string;
  signatures: OvrSignatureDto[];
  canEdit: boolean;
  canDelete: boolean;
  canAcknowledge: boolean;
  canSupervisorSign: boolean;
}

/** `OvrTableRequest`: the table request plus the employee's current department and team. */
export interface OvrTableRequest extends DataTableRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `OvrDashboardSummaryRequest`. */
export interface OvrDashboardSummaryRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `OvrDashboardSummaryDto`. */
export interface OvrDashboardSummaryDto {
  records: number;
  pending: number;
  completed: number;
}

/** `OvrCascadeRequest` (query string). */
export interface OvrCascadeRequest {
  violationTypeIds: number[];
  offenseLevelIds: number[];
}

export interface OvrViolationOptionDto {
  violationTypeId: number;
  name: string;
  /** BR-OVR-002: show "Please specify:" when ticked. */
  requiresExplanation: boolean;
}

export interface OvrOffenseLevelOptionDto {
  offenseLevelId: number;
  name: string;
}

export interface OvrOffenseItemOptionDto {
  offenseItemId: number;
  name: string;
  /** BR-OVR-002: the "Others" item. */
  requiresExplanation: boolean;
}

/** The "Policy violation" group of one ticked (and offered) level. */
export interface OvrOffenseItemGroupDto {
  offenseLevelId: number;
  offenseLevelName: string;
  items: OvrOffenseItemOptionDto[];
}

export interface OvrSanctionOptionDto {
  sanctionTypeId: number;
  name: string;
}

/**
 * `OvrCascadeDto` (BR-OVR-001): levels empty until a violation is ticked; one group per ticked level still offered;
 * sanctions empty until a level is ticked.
 */
export interface OvrCascadeDto {
  violations: OvrViolationOptionDto[];
  offenseLevels: OvrOffenseLevelOptionDto[];
  offenseItemGroups: OvrOffenseItemGroupDto[];
  sanctions: OvrSanctionOptionDto[];
}

/** `OvrEmployeePlacementDto` (BR-OVR-002). */
export interface OvrEmployeePlacementDto {
  employeeId: number;
  positionTitle?: string | null;
  departmentId?: number | null;
  departmentName?: string | null;
}

/** `OvrViolationTickRequest`. */
export interface OvrViolationTickRequest {
  violationTypeId: number;
  specifics?: string;
}

/** `OvrOffenseTickRequest`. */
export interface OvrOffenseTickRequest {
  offenseItemId: number;
  specifics?: string;
}

/** `UpdateOvrRequest`: the form fields an edit can change. */
export interface UpdateOvrRequest {
  teamLeadIds: number[];
  violations: OvrViolationTickRequest[];
  offenseLevelIds: number[];
  offenseItems: OvrOffenseTickRequest[];
  sanctionTypeIds: number[];
  discussionSummary: string;
  violationSummary: string;
  supervisorCommentsCommitments: string;
  additionalNotes: string;
}

/** `CreateOvrRequest`: as the edit, plus the employee and the optional supervisor signature (BR-OVR-003). */
export interface CreateOvrRequest extends UpdateOvrRequest {
  employeeId: number;
  supervisorSignature?: string;
}

/** `AcknowledgeOvrRequest` (BR-OVR-004). */
export interface AcknowledgeOvrRequest {
  employeeCommentsCommitments: string;
  signature: string;
  version: string;
}

/** `SupervisorSignOvrRequest` (rulings R10, R12). */
export interface SupervisorSignOvrRequest {
  signature: string;
}
