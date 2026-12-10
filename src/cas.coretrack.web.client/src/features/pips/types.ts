/**
 * Mirrors the PIP DTOs in `CAS.CoreTrack.Application/Features/Pips/PipDtos.cs` field for field (JSON is
 * camelCase). The server omits null properties, so every `string?` / `int?` there is optional.
 *
 * Wire format: `DateOnly` is `yyyy-MM-dd`; `DateTime` is Manila wall-clock time without an offset (ADR 0009).
 */
import type { DataTableRequest } from "@shared/types/api.types";

/** RecordStatus on the server (BR-PIP-004). */
export type PipStatus = "Pending" | "Completed";

/** One row of the table and of "My records" (`PipListItemDto`). */
export interface PipListItemDto {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  /** The position title copied onto the PIP. */
  employeePosition?: string | null;
  /** The department saved on the PIP. */
  departmentName?: string | null;
  /** "Report Date": the save date (CreatedAt). */
  reportDate: string;
  /** Typed as string so an unknown status from a newer server still renders. */
  status: PipStatus | (string & {});
  /** "Evaluator": who wrote the PIP (CreatedBy). */
  evaluatorId?: number | null;
  evaluatorName?: string | null;
  /** BR-PIP-008: the employee signed the PIP or any live check-in (a DL/STL/TL creator may no longer delete it). */
  hasEmployeeSignature: boolean;
}

/** `PipIssueDto`: one performance issue, sanitised rich text (legacy rows may be plain text). */
export interface PipIssueDto {
  issueId: number;
  issue: string;
  issueDetails?: string | null;
}

/** `PipSignatureDto`. Role is 'Supervisor' / 'Employee' on the PIP, 'Manager' / 'Employee' on a check-in. */
export interface PipSignatureDto {
  role: string;
  signedByEmployeeId?: number | null;
  signerName?: string | null;
  /** D5 PNG data URL. */
  signature: string;
  signedAt: string;
}

/** `PipCheckInNoteDto`: one objective's note; the name is the one copied at the last save. */
export interface PipCheckInNoteDto {
  objectiveId: number;
  objectiveName?: string | null;
  notes?: string | null;
}

/** `PipCheckInDto`: a live weekly check-in with the caller's flags. */
export interface PipCheckInDto {
  checkInId: number;
  checkInDate?: string | null;
  weeklyCheckoutDate?: string | null;
  evaluationStart?: string | null;
  evaluationEnd?: string | null;
  managerId?: number | null;
  managerName?: string | null;
  createdAt: string;
  /** Sent back by the check-in's acknowledgement; a check-in changed since answers 409. */
  version: string;
  /** The employee has signed it: it is locked. */
  isSignedByEmployee: boolean;
  notes: PipCheckInNoteDto[];
  signatures: PipSignatureDto[];
  canEdit: boolean;
  canDelete: boolean;
  canAcknowledge: boolean;
}

/** `PipDetailDto`: the detail page, the acknowledgement page, the edit page and the PDF. */
export interface PipDetailDto {
  id: number;
  employeeId: number;
  employeeFirstName?: string | null;
  employeeLastName?: string | null;
  employeeName?: string | null;
  positionTitle?: string | null;
  /** The employee's current active roster team (live; ADR 0011); null when not rostered. */
  businessUnit?: string | null;
  /** Saved at create, never changed by an edit. */
  departmentId?: number | null;
  departmentName?: string | null;
  l1ManagerId?: number | null;
  l1ManagerName?: string | null;
  l1PositionTitle?: string | null;
  l2ManagerId?: number | null;
  l2ManagerName?: string | null;
  l2PositionTitle?: string | null;
  periodStart?: string | null;
  periodEnd?: string | null;
  /** Weeks, two decimals, computed by the server. */
  reviewLength?: number | null;
  durationStart?: string | null;
  durationEnd?: string | null;
  firstMonthEndReview?: string | null;
  secondMonthEndReview?: string | null;
  issues: PipIssueDto[];
  status: PipStatus | (string & {});
  /** The employee has signed the PIP itself (check-ins do not count): the PIP is locked for edit. */
  isSignedByEmployee: boolean;
  supervisorId?: number | null;
  supervisorName?: string | null;
  createdAt: string;
  createdBy?: number | null;
  /** Moves on every PIP edit and every check-in add, sign or delete; the PIP's acknowledgement sends it back. */
  version: string;
  signatures: PipSignatureDto[];
  /** The live check-ins, oldest first. */
  checkIns: PipCheckInDto[];
  canEdit: boolean;
  canDelete: boolean;
  canAddCheckIn: boolean;
  canAcknowledge: boolean;
}

/** `PipReviewObjectiveDto`. */
export interface PipReviewObjectiveDto {
  objectiveId: number;
  name: string;
  displayOrder?: number | null;
}

/** `PipFormDto`: the issue cards a new PIP starts with, the cap, and the active review objectives. */
export interface PipFormDto {
  defaultIssueCount: number;
  maxIssues: number;
  reviewObjectives: PipReviewObjectiveDto[];
}

/** `PipTableRequest`: the table request plus the employee's current department and team. */
export interface PipTableRequest extends DataTableRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `PipDashboardSummaryRequest`. */
export interface PipDashboardSummaryRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `PipDashboardSummaryDto`. */
export interface PipDashboardSummaryDto {
  records: number;
  pending: number;
  completed: number;
}

/** `PipIssueRequest`: one card as posted; a card with both fields empty is dropped by the server. */
export interface PipIssueRequest {
  issue: string;
  issueDetails: string;
}

/** `CreatePipRequest` (JSON). No review length, department or position: the server computes and copies them. */
export interface CreatePipRequest {
  employeeId: number;
  l1ManagerId: number;
  l2ManagerId: number;
  periodStart: string;
  periodEnd: string;
  durationStart: string;
  durationEnd: string;
  firstMonthEndReview: string;
  secondMonthEndReview?: string | null;
  issues: PipIssueRequest[];
  supervisorSignature: string;
}

/** `UpdatePipRequest`: as create without the employee and the signature. */
export type UpdatePipRequest = Omit<CreatePipRequest, "employeeId" | "supervisorSignature">;

/** `AcknowledgePipRequest` / `AcknowledgePipCheckInRequest`: a signature and the version read. */
export interface SignRequest {
  signature: string;
  version: string;
}

/** `PipCheckInNoteRequest`. */
export interface PipCheckInNoteRequest {
  objectiveId: number;
  notes: string;
}

/** `UpdatePipCheckInRequest`. */
export interface UpdatePipCheckInRequest {
  checkInDate: string;
  weeklyCheckoutDate: string;
  evaluationStart: string;
  evaluationEnd: string;
  notes: PipCheckInNoteRequest[];
}

/** `CreatePipCheckInRequest`: as the edit plus the Manager / Team Leader signature. */
export interface CreatePipCheckInRequest extends UpdatePipCheckInRequest {
  managerSignature: string;
}
