import { createCrudApi } from "@shared/api/crudFactory";
import { request, requestBlob, requestVoid } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import type { ScorecardSummaryReportDto } from "@features/scorecards/types";
import type {
  AcknowledgeEvaluationRequest,
  CreateEvaluationRequest,
  EvaluationDashboardSummaryDto,
  EvaluationDashboardSummaryRequest,
  EvaluationDetailDto,
  EvaluationListItemDto,
  EvaluationSummaryReportRequest,
  EvaluationTableRequest,
  EvaluationTemplateDto,
  EvaluationTemplateRequest,
  UpdateEvaluationRequest,
} from "@features/performanceEvaluations/types";

const base = "/api/performance-evaluations";

/**
 * `PerformanceEvaluationsController` (`api/performance-evaluations`). The factory covers `getById`
 * (GET /{id}), `create` (POST /), `update` (PUT /{id}) and `remove` (DELETE /{id}); its `getAll`,
 * `getDropDown` and `getTable` are NOT endpoints here: use `getEvaluationTable`.
 */
export const performanceEvaluationsApi = {
  ...createCrudApi<EvaluationDetailDto, CreateEvaluationRequest, UpdateEvaluationRequest>("performance-evaluations"),

  /** POST /table: the dashboard; filters travel in the body. Scoped before paging (ADR 0006). */
  getEvaluationTable: (body: EvaluationTableRequest) =>
    request<DataTableResponse<EvaluationListItemDto>>({ url: `${base}/table`, method: "POST", data: body }),

  /** GET /dashboard-summary: the tiles, counted over the same scoped, filtered rows as the table. */
  getDashboardSummary: (params: EvaluationDashboardSummaryRequest) =>
    request<EvaluationDashboardSummaryDto>({ url: `${base}/dashboard-summary`, method: "GET", params }),

  /** GET /mine: every evaluation about the signed-in employee, newest first. */
  getMine: () => request<EvaluationListItemDto[]>({ url: `${base}/mine`, method: "GET" }),

  /**
   * GET /template?employeeId=: the form the server will score a new evaluation on (BR-PEV-009), resolved
   * from the employee's placement department. 404 out of scope, 409 about yourself or no form set up.
   */
  getTemplate: (params: EvaluationTemplateRequest) =>
    request<EvaluationTemplateDto>({ url: `${base}/template`, method: "GET", params }),

  /** GET /summary-report: the entry form's live Summary Report; nothing is saved. */
  getSummaryReport: (params: EvaluationSummaryReportRequest) =>
    request<ScorecardSummaryReportDto>({ url: `${base}/summary-report`, method: "GET", params }),

  /** POST /{id}/acknowledge: the subject's signature alone (BR-PEV-005). */
  acknowledge: (id: number, body: AcknowledgeEvaluationRequest) =>
    requestVoid({ url: `${base}/${id}/acknowledge`, method: "POST", data: body }),

  /** POST /{id}/email: Pending → the to-sign email to the employee; Completed → re-sends the signed PDF. */
  email: (id: number) => requestVoid({ url: `${base}/${id}/email`, method: "POST" }),

  /** GET /{id}/pdf: `application/pdf` bytes, fetched as a Blob through the authenticated client. */
  downloadPdf: (id: number) => requestBlob({ url: `${base}/${id}/pdf`, method: "GET" }),

  getDepartments: () => request<DropDownDto[]>({ url: `${base}/dropdowns/departments`, method: "GET" }),

  getBusinessUnits: (departmentId: number) =>
    request<DropDownDto[]>({ url: `${base}/dropdowns/business-units`, method: "GET", params: { departmentId } }),

  /** Both ids are required: the server lists the roster members of one team (BR-ACC-010). */
  getEmployees: (departmentId: number, businessUnitId: number) =>
    request<DropDownDto[]>({
      url: `${base}/dropdowns/employees`,
      method: "GET",
      params: { departmentId, businessUnitId },
    }),
};
