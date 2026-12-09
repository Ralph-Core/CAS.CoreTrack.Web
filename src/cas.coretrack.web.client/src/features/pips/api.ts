import { createCrudApi } from "@shared/api/crudFactory";
import { request, requestBlob, requestVoid } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import type {
  CreatePipCheckInRequest,
  CreatePipRequest,
  PipDashboardSummaryDto,
  PipDashboardSummaryRequest,
  PipDetailDto,
  PipFormDto,
  PipListItemDto,
  PipTableRequest,
  SignRequest,
  UpdatePipCheckInRequest,
  UpdatePipRequest,
} from "@features/pips/types";

const base = "/api/pips";

/**
 * `PipsController` (`api/pips`). The factory covers `getById` (GET /{id}), `create` (POST /, JSON),
 * `update` (PUT /{id}, JSON) and `remove` (DELETE /{id}); the query factory's mutations invalidate every "pips"
 * key. The factory's `getAll`, `getDropDown` and `getTable` are NOT endpoints: use `getPipTable`.
 */
const crud = createCrudApi<PipDetailDto, CreatePipRequest, UpdatePipRequest>("pips");

export const pipsApi = {
  ...crud,

  /** POST /table: the dashboard; filters travel in the body. Scoped before paging (ADR 0006). */
  getPipTable: (body: PipTableRequest) =>
    request<DataTableResponse<PipListItemDto>>({ url: `${base}/table`, method: "POST", data: body }),

  /** GET /dashboard-summary: the tiles, counted over the same scoped, filtered rows as the table. */
  getDashboardSummary: (params: PipDashboardSummaryRequest) =>
    request<PipDashboardSummaryDto>({ url: `${base}/dashboard-summary`, method: "GET", params }),

  /** GET /mine: every PIP about the signed-in employee, newest first. */
  getMine: () => request<PipListItemDto[]>({ url: `${base}/mine`, method: "GET" }),

  /** GET /form: the issue cards a new PIP starts with, the issue cap and the active review objectives. */
  getForm: () => request<PipFormDto>({ url: `${base}/form`, method: "GET" }),

  /** POST /{id}/acknowledge: the employee's signature with the PIP version read. */
  acknowledge: (id: number, body: SignRequest) =>
    requestVoid({ url: `${base}/${id}/acknowledge`, method: "POST", data: body }),

  /** POST /{id}/check-ins: a new weekly check-in; answers the PIP with its check-ins. */
  addCheckIn: (id: number, body: CreatePipCheckInRequest) =>
    request<PipDetailDto>({ url: `${base}/${id}/check-ins`, method: "POST", data: body }),

  /** PUT /{id}/check-ins/{checkInId}: dates and notes of an unsigned check-in; answers the PIP. */
  updateCheckIn: (id: number, checkInId: number, body: UpdatePipCheckInRequest) =>
    request<PipDetailDto>({ url: `${base}/${id}/check-ins/${checkInId}`, method: "PUT", data: body }),

  /** POST /{id}/check-ins/{checkInId}/acknowledge: the employee's signature with the check-in version read. */
  acknowledgeCheckIn: (id: number, checkInId: number, body: SignRequest) =>
    requestVoid({ url: `${base}/${id}/check-ins/${checkInId}/acknowledge`, method: "POST", data: body }),

  /** DELETE /{id}/check-ins/{checkInId}: soft delete. */
  deleteCheckIn: (id: number, checkInId: number) =>
    requestVoid({ url: `${base}/${id}/check-ins/${checkInId}`, method: "DELETE" }),

  /** GET /{id}/pdf: the PIP followed by its live check-ins, as a Blob through the authenticated client. */
  downloadPdf: (id: number) => requestBlob({ url: `${base}/${id}/pdf`, method: "GET" }),

  getDepartments: () => request<DropDownDto[]>({ url: `${base}/dropdowns/departments`, method: "GET" }),

  getBusinessUnits: (departmentId: number) =>
    request<DropDownDto[]>({ url: `${base}/dropdowns/business-units`, method: "GET", params: { departmentId } }),

  /** Both ids are required: the server lists the roster members of one team (BR-ACC-010). */
  getEmployees: (departmentId: number, businessUnitId: number) =>
    request<DropDownDto[]>({ url: `${base}/dropdowns/employees`, method: "GET", params: { departmentId, businessUnitId } }),

  /** GET /dropdowns/managers (pip.create): the L1 / L2 Manager picker. */
  getManagers: () => request<DropDownDto[]>({ url: `${base}/dropdowns/managers`, method: "GET" }),
};
