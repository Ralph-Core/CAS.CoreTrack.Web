/**
 * Mirrors the Coaching DTOs in `CAS.CoreTrack.Application/Features/Coaching/CoachingDtos.cs` field for field
 * (JSON is camelCase). The server omits null properties, so every `string?` / `int?` there is optional.
 *
 * Wire format: `DateTime` is Manila wall-clock time without an offset (ADR 0009).
 */
import type { DataTableRequest } from "@shared/types/api.types";
import type { ScorecardSignatureDto } from "@features/scorecards/types";

/** RecordStatus on the server (BR-SIG-005). */
export type CoachingStatus = "Pending" | "Completed";

/** One row of the table and of "My records" (`CoachingListItemDto`). */
export interface CoachingListItemDto {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  /** The employee's current HRIS position (live, not stored on the log). */
  employeePosition?: string | null;
  /** Who wrote the log (CreatedBy). */
  supervisorId?: number | null;
  supervisorName?: string | null;
  /** The department saved on the log (BR-CCH-006). */
  departmentName?: string | null;
  /** BR-CCH-003: the save date (CreatedAt). */
  coachingDate: string;
  /** The old "Coaching Actions": the names of the categories with at least one tick, in display order. */
  categories: string[];
  /** Typed as string so an unknown status from a newer server still renders. */
  status: CoachingStatus | (string & {});
}

/** `CoachingChecklistItemDto`: one checkbox as a log shows it. */
export interface CoachingChecklistItemDto {
  itemId: number;
  code: string;
  name: string;
  /** "Others": ticking it needs text (BR-CCH-002). */
  requiresExplanation: boolean;
  /** False when retired or no longer fitting the department; a tick on it may stay on edit (BR-CCH-005). */
  isActive: boolean;
  isTicked: boolean;
  /** The "Others" text saved with the tick, plain text. */
  specifics?: string | null;
}

/** `CoachingChecklistCategoryDto`: one checklist (cch.Categories) as a log shows it. */
export interface CoachingChecklistCategoryDto {
  categoryId: number;
  code: string;
  name: string;
  isActive: boolean;
  items: CoachingChecklistItemDto[];
}

/** `CoachingAttachmentDto`: a live supporting PDF; download through `{id}/attachments/{attachmentId}`. */
export interface CoachingAttachmentDto {
  attachmentId: number;
  fileName: string;
  sizeBytes: number;
  createdAt: string;
}

/** `CoachingSignatureDto`: the same shape as Scorecard's ('supervisor' / 'employee'). */
export type CoachingSignatureDto = ScorecardSignatureDto;

/** `CoachingDetailDto`: the detail page, the acknowledgement page, the edit page and the PDF. */
export interface CoachingDetailDto {
  id: number;
  employeeId: number;
  employeeFirstName?: string | null;
  employeeLastName?: string | null;
  employeeName?: string | null;
  employeePosition?: string | null;
  /** The employee's current active roster team (live; ADR 0011); null when not rostered. */
  businessUnit?: string | null;
  /** BR-CCH-006: saved at create, never changed by an edit. Absent only on a migrated log. */
  departmentId?: number | null;
  departmentName?: string | null;
  supervisorId?: number | null;
  supervisorName?: string | null;
  /** BR-CCH-003: the save date (CreatedAt). */
  coachingDate: string;
  checklist: CoachingChecklistCategoryDto[];
  /** Sanitised rich text (ruling R6). */
  perfConcerns?: string | null;
  supervisorNotes?: string | null;
  /** Migrated logs only: shown read-only when present. */
  startDoing?: string | null;
  stopDoing?: string | null;
  continueDoing?: string | null;
  /** Sanitised rich text (BR-CCH-004). */
  employeeResponse?: string | null;
  employeeCommitment?: string | null;
  attachments: CoachingAttachmentDto[];
  /** A migrated log's old attachment name: display only, no download (ruling R4). */
  migratedAttachmentFileName?: string | null;
  status: CoachingStatus | (string & {});
  /** The employee has signed: the log is locked (BR-CCH-004). */
  isSignedByEmployee: boolean;
  createdAt: string;
  createdBy?: number | null;
  /** Sent back by the acknowledgement; a log changed since answers 409. */
  version: string;
  signatures: CoachingSignatureDto[];
}

/** `CoachingFormItemDto`. */
export interface CoachingFormItemDto {
  itemId: number;
  code: string;
  name: string;
  requiresExplanation: boolean;
}

/** `CoachingFormCategoryDto`. */
export interface CoachingFormCategoryDto {
  categoryId: number;
  code: string;
  name: string;
  items: CoachingFormItemDto[];
}

/** `CoachingFormDto`: the checklists a new log offers (BR-CCH-005), for the employee's placement department. */
export interface CoachingFormDto {
  departmentId?: number | null;
  /** The placement department's name (with `employeeId` only). */
  departmentName?: string | null;
  categories: CoachingFormCategoryDto[];
}

/** `CoachingTemplateDto`: an active template the PDF dialog offers (ruling R12). */
export interface CoachingTemplateDto {
  templateId: number;
  name: string;
}

/** `CoachingTableRequest`: the table request plus the employee's current department and team. */
export interface CoachingTableRequest extends DataTableRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `CoachingDashboardSummaryRequest`. */
export interface CoachingDashboardSummaryRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `CoachingDashboardSummaryDto`. */
export interface CoachingDashboardSummaryDto {
  records: number;
  pending: number;
  completed: number;
}

/** `CoachingTickRequest`: one ticked box (BR-CCH-001). */
export interface CoachingTickRequest {
  categoryId: number;
  itemId: number;
  /** The "Others" text (BR-CCH-002); sent only for an item that needs it. */
  specifics?: string | null;
}

/**
 * `CreateCoachingRequest` plus the PDFs, as the client holds them before they are posted as
 * multipart/form-data (`lib/formData.ts`). There is no date (BR-CCH-003).
 */
export interface CreateCoachingInput {
  /** Display only; the server checks it equals the employee's placement department (BR-CCH-006). */
  departmentId?: number | null;
  employeeId: number;
  ticks: CoachingTickRequest[];
  perfConcerns: string;
  supervisorNotes: string;
  supervisorSignature: string;
  files: File[];
}

/** `UpdateCoachingRequest` plus the new PDFs (multipart, like create). */
export interface UpdateCoachingInput {
  ticks: CoachingTickRequest[];
  perfConcerns: string;
  supervisorNotes: string;
  removedAttachmentIds: number[];
  files: File[];
}

/** `AcknowledgeCoachingRequest` (JSON). */
export interface AcknowledgeCoachingRequest {
  employeeResponse: string;
  employeeCommitment: string;
  signature: string;
  version: string;
}
