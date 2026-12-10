/**
 * Mirrors the Scorecard DTOs in `CAS.CoreTrack.Application/Features/Scorecards/ScorecardDtos.cs`
 * field for field (JSON is camelCase). The server omits null properties
 * (`DefaultIgnoreCondition.WhenWritingNull`), so every `string?` / `int?` / `DateTime?` there is
 * optional here, not merely nullable.
 *
 * Wire formats: `DateOnly` is `YYYY-MM-DD`; `DateTime` is Manila wall-clock time without an offset
 * (ADR 0009); `TimeSpan` is `hh:mm:ss` (or `d.hh:mm:ss`).
 */
import type { DataTableRequest } from "@shared/types/api.types";
import type { Sfr3ScoreRow } from "@shared/coretrack/lib/sfr3";

/** RecordStatus on the server (BR-SIG-005). */
export type ScorecardStatus = "Pending" | "Completed";

/** One row of the table and of "My records" (`ScorecardListItemDto`). */
export interface ScorecardListItemDto {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  evaluatorId: number;
  evaluatorName?: string | null;
  /** The department copied onto the record at submit. */
  departmentName?: string | null;
  evaluationDate: string;
  periodStartDate: string;
  periodEndDate: string;
  /** Typed as string so an unknown status from a newer server still renders. */
  status: ScorecardStatus | (string & {});
  createdAt: string;
}

/** `ScorecardSignatureDto`. Role is stored lowercase (`supervisor`, `employee`); migrated rows may differ in case. */
export interface ScorecardSignatureDto {
  role: string;
  signedByEmployeeId: number;
  signerName?: string | null;
  /** D5 PNG data URL. */
  signature: string;
  signedAt: string;
}

/** `SummaryAttendanceRow`: one ABSENT / LATE / UNDERTIME day (BR-SCR-002). */
export interface SummaryAttendanceRow {
  shiftDate: string;
  shiftStart?: string | null;
  shiftEnd?: string | null;
  clockIn?: string | null;
  clockOut?: string | null;
  attendanceRemarks: string;
  late?: string | null;
  undertime?: string | null;
}

/** `ScorecardScoreDto`; the shared SFR3 cards take it as is. */
export type ScorecardScoreDto = Sfr3ScoreRow;

/**
 * `ScorecardSummaryReportDto`. `showSfr3Metrics` / `showSfr3Aggregates` are the card flags; on a
 * saved scorecard they are the ones frozen with the snapshot (BR-SCR-003, BR-SCR-005). A flag that
 * is true with an empty list means "No available report".
 */
export interface ScorecardSummaryReportDto {
  attendance: SummaryAttendanceRow[];
  absenceCount: number;
  lateCount: number;
  showSfr3Metrics: boolean;
  sfr3Metrics: ScorecardScoreDto[];
  showSfr3Aggregates: boolean;
  sfr3Aggregates: ScorecardScoreDto[];
}

/** `ScorecardDetailDto`: the detail page, the acknowledgement page and the PDF. */
export interface ScorecardDetailDto {
  id: number;
  employeeId: number;
  employeeFirstName?: string | null;
  employeeLastName?: string | null;
  employeeName?: string | null;
  /** Copied at submit. */
  employeePosition?: string | null;
  departmentId?: number | null;
  departmentName?: string | null;
  /** The employee's current active roster team (ADR 0011); live, not snapshotted; null when not rostered. */
  businessUnit?: string | null;
  evaluatorId: number;
  evaluatorName?: string | null;
  evaluationDate: string;
  periodStartDate: string;
  periodEndDate: string;
  supervisorComments?: string | null;
  agentComments?: string | null;
  status: ScorecardStatus | (string & {});
  /** The employee has signed: locked for edit (BR-SIG-002). */
  isSignedByEmployee: boolean;
  snapshotAt?: string | null;
  createdAt: string;
  createdBy?: number | null;
  /** `UpdatedAt ?? CreatedAt`: sent back unchanged with the acknowledgement; an edit since answers 409 (SEC M4). */
  version: string;
  signatures: ScorecardSignatureDto[];
  /** The stored snapshot, never recomputed on read (BR-SCR-005). */
  summaryReport: ScorecardSummaryReportDto;
}

/** `ScorecardDashboardSummaryRequest`: the dashboard tiles' filters (query string). */
export interface ScorecardDashboardSummaryRequest {
  departmentId?: number;
  businessUnitId?: number;
}

/**
 * `ScorecardDashboardSummaryDto`: all-time counts over the rows the table lists. `sfr3Employees` is
 * distinct employees with a scorecard that shows an SFR3 card (the frozen per-record flags).
 */
export interface ScorecardDashboardSummaryDto {
  records: number;
  completed: number;
  pending: number;
  sfr3Employees: number;
}

/** `ScorecardTableRequest`: the table request plus the old dashboard's two filters (in the body). */
export interface ScorecardTableRequest extends DataTableRequest {
  /** The employee's CURRENT HRIS department. */
  departmentId?: number;
  /** The employee's CURRENT active roster team ("Business Unit", ADR 0011). */
  businessUnitId?: number;
}

/** `CreateScorecardRequest` (BR-SCR-001). Evaluator, position and stored department come from the server. */
export interface CreateScorecardRequest {
  departmentId: number;
  employeeId: number;
  evaluationDate: string | null;
  periodStartDate: string | null;
  periodEndDate: string | null;
  supervisorComments: string | null;
  /** D5 PNG data URL; stored as the 'supervisor' signature. */
  supervisorSignature: string | null;
}

/** `UpdateScorecardRequest`: until the employee signs (BR-SIG-002). No client screen edits yet. */
export interface UpdateScorecardRequest {
  evaluationDate: string | null;
  periodStartDate: string | null;
  periodEndDate: string | null;
  supervisorComments: string | null;
}

/** `AcknowledgeScorecardRequest` (BR-SCR-004). */
export interface AcknowledgeScorecardRequest {
  agentComments: string | null;
  /** D5 PNG data URL; stored as the 'employee' signature. */
  signature: string | null;
  /** The loaded `ScorecardDetailDto.version` (required; SEC M4). */
  version: string;
}

/** `ScorecardSummaryReportRequest` (query string of `GET /summary-report`). */
export interface ScorecardSummaryReportRequest {
  employeeId: number;
  periodStartDate: string;
  periodEndDate: string;
}
