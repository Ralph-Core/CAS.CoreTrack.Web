/**
 * Mirrors the Performance Evaluation DTOs in
 * `CAS.CoreTrack.Application/Features/PerformanceEvaluations/EvaluationDtos.cs` field for field (JSON is
 * camelCase). The server omits null properties, so every `string?` / `int?` / `decimal?` there is optional.
 *
 * Wire formats: `DateOnly` is `YYYY-MM-DD`; `DateTime` is Manila wall-clock time without an offset
 * (ADR 0009); `decimal` is a JSON number.
 */
import type { DataTableRequest } from "@shared/types/api.types";
import type { ScorecardSignatureDto, ScorecardSummaryReportDto } from "@features/scorecards/types";

/** RecordStatus on the server (BR-SIG-005). */
export type EvaluationStatus = "Pending" | "Completed";

/** One row of the table and of "My records" (`EvaluationListItemDto`). */
export interface EvaluationListItemDto {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  evaluatorId: number;
  evaluatorName?: string | null;
  /** The department copied onto the evaluation at submit. */
  departmentName?: string | null;
  evaluationDate: string;
  periodStartDate: string;
  periodEndDate: string;
  /** The stored overall, 3 decimals (BR-PEV-003); absent only on a migrated row that has none. */
  overallScore?: number | null;
  /** The band label frozen at save (BR-PEV-008). */
  ratingLabel?: string | null;
  /** Typed as string so an unknown status from a newer server still renders. */
  status: EvaluationStatus | (string & {});
  createdAt: string;
}

/** `EvaluationSignatureDto`: the same shape as Scorecard's ('supervisor' / 'employee'; migrated rows may differ in case). */
export type EvaluationSignatureDto = ScorecardSignatureDto;

/** `EvaluationScoreItemDto`: one criterion's saved score and note. */
export interface EvaluationScoreItemDto {
  criterionId: number;
  criterionName: string;
  description?: string | null;
  score: number;
  comment?: string | null;
}

/** `EvaluationSectionResultDto`: one scored section with its SAVED weight (BR-PEV-008). */
export interface EvaluationSectionResultDto {
  sectionId: number;
  title: string;
  description?: string | null;
  /** The saved weight, 30 = 30%. */
  percentage: number;
  /** BR-PEV-002: the weighted contribution, UNROUNDED (BR-PEV-003). Format it for display only. */
  rating: number;
  items: EvaluationScoreItemDto[];
}

/** `EvaluationRatingBandDto` (pev.RatingScales). The band is the highest minScore the overall reaches (BR-PEV-004). */
export interface EvaluationRatingBandDto {
  ratingId: number;
  label: string;
  minScore: number;
  /** Display only. */
  maxScore?: number | null;
}

/** `EvaluationDetailDto`: the detail page, the acknowledgement page and the PDF. */
export interface EvaluationDetailDto {
  id: number;
  templateId: number;
  templateName?: string | null;
  employeeId: number;
  employeeFirstName?: string | null;
  employeeLastName?: string | null;
  employeeName?: string | null;
  /** Copied at submit. */
  employeePosition?: string | null;
  /** The stored department (the employee's placement at submit). */
  departmentId?: number | null;
  departmentName?: string | null;
  /** The employee's current active roster team (ADR 0011); live, not snapshotted; null when not rostered. */
  businessUnit?: string | null;
  evaluatorId: number;
  evaluatorName?: string | null;
  evaluationDate: string;
  periodStartDate: string;
  periodEndDate: string;
  /** As saved (BR-PEV-008): never recomputed from the live template or bands. */
  overallScore?: number | null;
  ratingId?: number | null;
  ratingLabel?: string | null;
  /** In template display order, with their SAVED weights. */
  sections: EvaluationSectionResultDto[];
  /** The template's CURRENT bands, for the edit page's live preview only. */
  ratingBands: EvaluationRatingBandDto[];
  /** Developmental Action Plan, sanitised rich text (BR-PEV-006). */
  strengths?: string | null;
  areasForImprovement?: string | null;
  additionalRemarks?: string | null;
  status: EvaluationStatus | (string & {});
  /** The employee has signed: locked for edit (BR-SIG-002). */
  isSignedByEmployee: boolean;
  snapshotAt?: string | null;
  createdAt: string;
  createdBy?: number | null;
  /** `UpdatedAt ?? CreatedAt`: sent back unchanged with the acknowledgement; an edit since answers 409 (SEC M4). */
  version: string;
  signatures: EvaluationSignatureDto[];
  /** The stored snapshot with its frozen SFR3 card flags (BR-PEV-010); the same shape as Scorecard's. */
  summaryReport: ScorecardSummaryReportDto;
}

/** `EvaluationTemplateCriterionDto`. */
export interface EvaluationTemplateCriterionDto {
  criterionId: number;
  criterionName: string;
  description?: string | null;
}

/** `EvaluationTemplateSectionDto`. */
export interface EvaluationTemplateSectionDto {
  sectionId: number;
  title: string;
  description?: string | null;
  /** The live weight, 30 = 30% (BR-PEV-001). */
  percentage: number;
  criteria: EvaluationTemplateCriterionDto[];
}

/** `EvaluationTemplateDto`: the form a new evaluation is scored on (BR-PEV-009). */
export interface EvaluationTemplateDto {
  templateId: number;
  templateName: string;
  description?: string | null;
  /** True when the department has no active mapped template and the default applies. */
  isDefault: boolean;
  /** The department the template was resolved for (with employeeId: the employee's placement). */
  departmentId?: number | null;
  sections: EvaluationTemplateSectionDto[];
  ratingBands: EvaluationRatingBandDto[];
}

/** `GET template` query: with employeeId the server resolves the employee's placement department. */
export interface EvaluationTemplateRequest {
  employeeId?: number;
  departmentId?: number;
}

/** `EvaluationTableRequest`: the table request plus the two dashboard filters (in the body). */
export interface EvaluationTableRequest extends DataTableRequest {
  /** The employee's CURRENT HRIS department. */
  departmentId?: number;
  /** The employee's CURRENT active roster team ("Business Unit", ADR 0011). */
  businessUnitId?: number;
}

/** `EvaluationDashboardSummaryRequest` (query string). */
export interface EvaluationDashboardSummaryRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/** `EvaluationDashboardSummaryDto`: counts over the rows the table lists. */
export interface EvaluationDashboardSummaryDto {
  records: number;
  completed: number;
  pending: number;
  sfr3Employees: number;
}

/** `EvaluationScoreRequest`: every criterion of the form, once (BR-PEV-001). */
export interface EvaluationScoreRequest {
  criterionId: number;
  /** 0 to 5, at most 2 decimals. */
  score: number | null;
  /** "Note / Remarks", plain text, optional. */
  comment: string | null;
}

/** `CreateEvaluationRequest` (BR-PEV-006). Evaluator, position, stored department and template come from the server. */
export interface CreateEvaluationRequest {
  /** The picker's department: required but display-only (the server uses the employee's placement). */
  departmentId: number;
  employeeId: number;
  evaluationDate: string | null;
  periodStartDate: string | null;
  periodEndDate: string | null;
  responses: EvaluationScoreRequest[];
  strengths: string | null;
  areasForImprovement: string | null;
  additionalRemarks: string | null;
  /** D5 PNG data URL; stored as the 'supervisor' signature. */
  supervisorSignature: string | null;
}

/** `UpdateEvaluationRequest`: until the employee signs (BR-SIG-002); responses are exactly the saved criteria. */
export interface UpdateEvaluationRequest {
  evaluationDate: string | null;
  periodStartDate: string | null;
  periodEndDate: string | null;
  responses: EvaluationScoreRequest[];
  strengths: string | null;
  areasForImprovement: string | null;
  additionalRemarks: string | null;
}

/** `AcknowledgeEvaluationRequest` (BR-PEV-005): the signature alone, with the version of the evaluation read. */
export interface AcknowledgeEvaluationRequest {
  /** D5 PNG data URL; stored as the 'employee' signature. */
  signature: string | null;
  /** The loaded `EvaluationDetailDto.version` (required; SEC M4). */
  version: string;
}

/** `EvaluationSummaryReportRequest` (query string of `GET /summary-report`). */
export interface EvaluationSummaryReportRequest {
  employeeId: number;
  periodStartDate: string;
  periodEndDate: string;
}
