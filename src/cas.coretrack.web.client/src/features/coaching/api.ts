import { createCrudApi } from "@shared/api/crudFactory";
import { request, requestBlob, requestVoid } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { toCreateFormData, toUpdateFormData } from "@features/coaching/lib/formData";
import type {
  AcknowledgeCoachingRequest,
  CoachingDashboardSummaryDto,
  CoachingDashboardSummaryRequest,
  CoachingDetailDto,
  CoachingFormDto,
  CoachingListItemDto,
  CoachingTableRequest,
  CoachingTemplateDto,
  CreateCoachingInput,
  UpdateCoachingInput,
} from "@features/coaching/types";

const base = "/api/coaching";

/**
 * `CoachingController` (`api/coaching`). The factory covers `getById` (GET /{id}) and `remove` (DELETE /{id});
 * `create` (POST /) and `update` (PUT /{id}) are multipart/form-data here (the PDFs travel with the log), so
 * they are replaced below with the same signatures, and the query factory's mutations still invalidate every
 * "coaching" key. The factory's `getAll`, `getDropDown` and `getTable` are NOT endpoints: use `getCoachingTable`.
 */
const crud = createCrudApi<CoachingDetailDto, CreateCoachingInput, UpdateCoachingInput>("coaching");

export const coachingApi = {
  ...crud,

  /** POST / (multipart): the log, its ticks, the two rich fields, the supervisor's signature and `files`. */
  create: (input: CreateCoachingInput) =>
    request<CoachingDetailDto>({ url: base, method: "POST", data: toCreateFormData(input) }),

  /** PUT /{id} (multipart): ticks, rich fields, `RemovedAttachmentIds` and new `files`; while Pending only. */
  update: (id: number, input: UpdateCoachingInput) =>
    request<CoachingDetailDto>({ url: `${base}/${id}`, method: "PUT", data: toUpdateFormData(input) }),

  /** POST /table: the dashboard; filters travel in the body. Scoped before paging (ADR 0006). */
  getCoachingTable: (body: CoachingTableRequest) =>
    request<DataTableResponse<CoachingListItemDto>>({ url: `${base}/table`, method: "POST", data: body }),

  /** GET /dashboard-summary: the tiles, counted over the same scoped, filtered rows as the table. */
  getDashboardSummary: (params: CoachingDashboardSummaryRequest) =>
    request<CoachingDashboardSummaryDto>({ url: `${base}/dashboard-summary`, method: "GET", params }),

  /** GET /mine: every log about the signed-in employee, newest first. */
  getMine: () => request<CoachingListItemDto[]>({ url: `${base}/mine`, method: "GET" }),

  /**
   * GET /form?employeeId=: the checklists for the employee's placement department (BR-CCH-005, BR-CCH-006), and
   * that department. 404 out of scope, 409 about yourself.
   */
  getForm: (employeeId: number) => request<CoachingFormDto>({ url: `${base}/form`, method: "GET", params: { employeeId } }),

  /** GET /templates: the active templates the download dialog offers (ruling R12). */
  getTemplates: () => request<CoachingTemplateDto[]>({ url: `${base}/templates`, method: "GET" }),

  /** POST /{id}/acknowledge: response, commitment and signature with the version read (BR-CCH-004). */
  acknowledge: (id: number, body: AcknowledgeCoachingRequest) =>
    requestVoid({ url: `${base}/${id}/acknowledge`, method: "POST", data: body }),

  /** GET /{id}/pdf?templateId=: the log rendered with a template, as a Blob through the authenticated client. */
  downloadPdf: (id: number, templateId?: number) =>
    requestBlob({ url: `${base}/${id}/pdf`, method: "GET", params: templateId ? { templateId } : undefined }),

  /** GET /{id}/attachments/{attachmentId}: one supporting PDF; the server checks the log's scope first. */
  downloadAttachment: (id: number, attachmentId: number) =>
    requestBlob({ url: `${base}/${id}/attachments/${attachmentId}`, method: "GET" }),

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
