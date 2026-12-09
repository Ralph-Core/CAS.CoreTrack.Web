import { createCrudApi } from "@shared/api/crudFactory";
import { request, requestBlob, requestVoid } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import type {
  AcknowledgeOvrRequest,
  CreateOvrRequest,
  OvrCascadeDto,
  OvrCascadeRequest,
  OvrDashboardSummaryDto,
  OvrDashboardSummaryRequest,
  OvrDetailDto,
  OvrEmployeePlacementDto,
  OvrListItemDto,
  OvrTableRequest,
  SupervisorSignOvrRequest,
  UpdateOvrRequest,
} from "@features/violationReports/types";

const base = "/api/violation-reports";

/**
 * `ViolationReportsController` (`api/violation-reports`). The factory covers `getById` (GET /{id}), `create`
 * (POST /), `update` (PUT /{id}) and `remove` (DELETE /{id}); the query factory's mutations invalidate every
 * "violation-reports" key. The factory's `getAll`, `getDropDown` and `getTable` are NOT endpoints: use `getOvrTable`.
 */
const crud = createCrudApi<OvrDetailDto, CreateOvrRequest, UpdateOvrRequest>("violation-reports");

export const ovrApi = {
  ...crud,

  /** POST /table: the dashboard; filters travel in the body. Scoped before paging (ADR 0006). */
  getOvrTable: (body: OvrTableRequest) =>
    request<DataTableResponse<OvrListItemDto>>({ url: `${base}/table`, method: "POST", data: body }),

  /** GET /dashboard-summary: the tiles, over the same scoped, filtered rows as the table. */
  getDashboardSummary: (params: OvrDashboardSummaryRequest) =>
    request<OvrDashboardSummaryDto>({ url: `${base}/dashboard-summary`, method: "GET", params }),

  /** GET /mine: every report about the signed-in employee, newest first. */
  getMine: () => request<OvrListItemDto[]>({ url: `${base}/mine`, method: "GET" }),

  /**
   * GET /cascade (BR-OVR-001): the options of every step for the current ticks. ASP.NET binds a repeated key
   * (`violationTypeIds=1&violationTypeIds=2`), not axios' default `violationTypeIds[]=1`, hence `indexes: null`.
   */
  getCascade: (params: OvrCascadeRequest) =>
    request<OvrCascadeDto>({ url: `${base}/cascade`, method: "GET", params, paramsSerializer: { indexes: null } }),

  /** POST /{id}/acknowledge: the subject's comments, signature and the version read (BR-OVR-004). */
  acknowledge: (id: number, body: AcknowledgeOvrRequest) =>
    requestVoid({ url: `${base}/${id}/acknowledge`, method: "POST", data: body }),

  /** POST /{id}/supervisor-sign: the supervisor signature added while Pending (rulings R10, R12). */
  supervisorSign: (id: number, body: SupervisorSignOvrRequest) =>
    requestVoid({ url: `${base}/${id}/supervisor-sign`, method: "POST", data: body }),

  /** GET /{id}/pdf: the report as saved, as a Blob through the authenticated client. */
  downloadPdf: (id: number) => requestBlob({ url: `${base}/${id}/pdf`, method: "GET" }),

  /** GET /employees/{id}/placement (ovr.create): position and department from HRIS (BR-OVR-002). */
  getPlacement: (employeeId: number) =>
    request<OvrEmployeePlacementDto>({ url: `${base}/employees/${employeeId}/placement`, method: "GET" }),

  getDepartments: () => request<DropDownDto[]>({ url: `${base}/dropdowns/departments`, method: "GET" }),

  getBusinessUnits: (departmentId: number) =>
    request<DropDownDto[]>({ url: `${base}/dropdowns/business-units`, method: "GET", params: { departmentId } }),

  /** GET /dropdowns/employees: both ids are required, the roster members of one team (BR-OVR-002, BR-ACC-010); never the caller. */
  getEmployees: (departmentId: number, businessUnitId: number) =>
    request<DropDownDto[]>({ url: `${base}/dropdowns/employees`, method: "GET", params: { departmentId, businessUnitId } }),

  /** GET /dropdowns/team-leads (ovr.create): active operations Team Leads and Managers. */
  getTeamLeads: () => request<DropDownDto[]>({ url: `${base}/dropdowns/team-leads`, method: "GET" }),
};
