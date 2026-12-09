import { createCrudApi } from "@shared/api/crudFactory";
import { request, requestBlob, requestVoid } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import type {
  AcknowledgeScorecardRequest,
  CreateScorecardRequest,
  ScorecardDashboardSummaryDto,
  ScorecardDashboardSummaryRequest,
  ScorecardDetailDto,
  ScorecardListItemDto,
  ScorecardSummaryReportDto,
  ScorecardSummaryReportRequest,
  ScorecardTableRequest,
  UpdateScorecardRequest,
} from "@features/scorecards/types";

const base = "/api/scorecards";

/**
 * `ScorecardsController` (`api/scorecards`). The factory covers `getById` (GET /{id}), `create`
 * (POST /), `update` (PUT /{id}) and `remove` (DELETE /{id}); its `getAll`, `getDropDown` and
 * `getTable` are typed to the detail DTO and are NOT endpoints here: use `getScorecardTable`.
 */
export const scorecardsApi = {
  ...createCrudApi<ScorecardDetailDto, CreateScorecardRequest, UpdateScorecardRequest>("scorecards"),

  /** POST /table: the dashboard; filters travel in the body. Scoped before paging (ADR 0006). */
  getScorecardTable: (body: ScorecardTableRequest) =>
    request<DataTableResponse<ScorecardListItemDto>>({ url: `${base}/table`, method: "POST", data: body }),

  /** GET /dashboard-summary: the tiles, counted over the same scoped, filtered rows as the table. */
  getDashboardSummary: (params: ScorecardDashboardSummaryRequest) =>
    request<ScorecardDashboardSummaryDto>({ url: `${base}/dashboard-summary`, method: "GET", params }),

  /** GET /mine: every scorecard about the signed-in employee, newest evaluation first. */
  getMine: () => request<ScorecardListItemDto[]>({ url: `${base}/mine`, method: "GET" }),

  /** GET /summary-report: the entry form's live Summary Report; nothing is saved. 404 out of scope, 409 self/HR. */
  getSummaryReport: (params: ScorecardSummaryReportRequest) =>
    request<ScorecardSummaryReportDto>({ url: `${base}/summary-report`, method: "GET", params }),

  /** POST /{id}/acknowledge: the subject's comments and signature (BR-SCR-004). */
  acknowledge: (id: number, body: AcknowledgeScorecardRequest) =>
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
