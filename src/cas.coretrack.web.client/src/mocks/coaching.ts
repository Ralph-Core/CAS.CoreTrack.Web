import { HttpResponse, http } from "msw";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { PREVIEW_HEADER } from "@shared/coretrack/lib/preview";
import { fileProblem, FILE_PURPOSES } from "@shared/coretrack/lib/filePurposes";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { signatureProblem } from "@shared/coretrack/lib/signatureImage";
import {
  ACKNOWLEDGE_FIELDS, COACHING_MESSAGES, COACHING_RICH_LIMITS, CONCERN_FIELDS, MAX_ATTACHMENTS,
} from "@features/coaching/lib/richFields";
import type {
  AcknowledgeCoachingRequest, CoachingAttachmentDto, CoachingChecklistCategoryDto, CoachingDashboardSummaryDto,
  CoachingDetailDto, CoachingFormDto, CoachingListItemDto, CoachingTableRequest, CoachingTemplateDto, CoachingTickRequest,
} from "@features/coaching/types";
import { MOCK_ROLE, mockUser } from "./fixtures";
import {
  DEPARTMENTS, PDF, PEOPLE, RECORD_CHANGED, RECORD_CHANGED_RELOAD, TEAMS, manilaNow, nameOf, person,
} from "./scorecards";

/**
 * Mirrors CoachingController for UI work: the DTO shapes, the envelope, the multipart create/update with its 400
 * keys (`Ticks[i].Specifics`, `Files`, ...), 404 for a missing log, 409 for a refused action, and HR's lack of any
 * coaching permission (403, decision D2). Shape only: scope, the department item rule and file content checks are
 * the server's; the contract is checked against the API.
 */
const ME = mockUser.referenceId;
const base = "/api/coaching";
const TINY_PNG = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAAKklEQVR42mNYLG9KEpImEdwkETCMOmjUQaMOGnXQqINGHTTqoFEH0ddBAM6X0y5MCo2lAAAAAElFTkSuQmCC";

interface MockItem { itemId: number; categoryId: number; code: string; name: string; others?: boolean; retired?: boolean; departments?: number[] }

/** The seed's four checklists (Coaching_Schema.sql section 6), plus one retired item and one limited to department 7. */
const CATEGORIES = [
  { categoryId: 1, code: "FTC", name: "Follow Through Coaching" },
  { categoryId: 2, code: "OPC", name: "Ops Performance Coaching" },
  { categoryId: 3, code: "HRV", name: "Ops House Rules Violation Coaching" },
  { categoryId: 4, code: "PIP", name: "Ops PIP Coaching" },
];
const ITEMS: MockItem[] = [
  { itemId: 1, categoryId: 1, code: "FTC_QUALITY_ASSURANCE", name: "Quality Assurance" },
  { itemId: 2, categoryId: 1, code: "FTC_PEER_COACHING", name: "Peer Coaching" },
  { itemId: 3, categoryId: 1, code: "FTC_SIDE_BY_SIDE_COACHING", name: "Side-by-Side Coaching" },
  { itemId: 4, categoryId: 1, code: "FTC_CLIENT_REQUEST_COACHING", name: "Client Request Coaching" },
  { itemId: 20, categoryId: 1, code: "FTC_CALL_CALIBRATION", name: "Call Calibration", retired: true },
  { itemId: 5, categoryId: 1, code: "FTC_OTHERS", name: "Others", others: true },
  { itemId: 6, categoryId: 2, code: "OPC_MONTHLY_SCORECARD", name: "Monthly Scorecard" },
  { itemId: 7, categoryId: 2, code: "OPC_MISHANDLED_CASES", name: "Mishandled Cases" },
  { itemId: 8, categoryId: 2, code: "OPC_AUDIT_ERROR", name: "Audit Error" },
  { itemId: 9, categoryId: 2, code: "OPC_CLIENT_ESCALATIONS", name: "Client Escalations/Concerns" },
  { itemId: 10, categoryId: 2, code: "OPC_OTHERS", name: "Others", others: true },
  { itemId: 11, categoryId: 3, code: "HRV_OPS_HOUSE_RULES", name: "OPS House Rules" },
  { itemId: 12, categoryId: 3, code: "HRV_PROGRAM_SPECIFIC_RULES", name: "Program Specific House Rules", departments: [7] },
  { itemId: 13, categoryId: 3, code: "HRV_TRAINING_COC", name: "Training COC" },
  { itemId: 14, categoryId: 3, code: "HRV_CORE_COC_ATTENDANCE", name: "CORE COC on Attendance" },
  { itemId: 15, categoryId: 3, code: "HRV_OTHERS", name: "Others", others: true },
  { itemId: 16, categoryId: 4, code: "PIP_QUALITY_ASSURANCE", name: "Quality Assurance" },
  { itemId: 17, categoryId: 4, code: "PIP_MONTHLY_SCORECARD", name: "Monthly Scorecard" },
  { itemId: 18, categoryId: 4, code: "PIP_OVERALL_PERFORMANCE", name: "Overall Performance" },
  { itemId: 19, categoryId: 4, code: "PIP_OTHERS", name: "Others", others: true },
];
const TEMPLATES: CoachingTemplateDto[] = [
  { templateId: 1, name: "OPS F002 2025 OPS Follow Through Coaching Template" },
  { templateId: 2, name: "OPS F002 2024 Coaching Template" },
];

/** Ruling R7: active only; an item with department rows shows only for those departments. */
const offered = (item: MockItem, departmentId: number | null | undefined) =>
  !item.retired && (!item.departments || (departmentId != null && item.departments.includes(departmentId)));

type Tick = Required<Pick<CoachingTickRequest, "categoryId" | "itemId">> & { specifics?: string | null };

/** The detail's checklist: what a new log for the department offers today, plus every recorded tick. */
function checklist(departmentId: number | null | undefined, ticks: readonly Tick[]): CoachingChecklistCategoryDto[] {
  return CATEGORIES.map((category) => ({
    ...category,
    isActive: true,
    items: ITEMS.filter((i) => i.categoryId === category.categoryId)
      .filter((i) => offered(i, departmentId) || ticks.some((t) => t.itemId === i.itemId))
      .map((i) => {
        const tick = ticks.find((t) => t.itemId === i.itemId && t.categoryId === category.categoryId);
        return {
          itemId: i.itemId, code: i.code, name: i.name, requiresExplanation: i.others === true, isActive: offered(i, departmentId),
          isTicked: Boolean(tick), specifics: tick && i.others ? tick.specifics ?? null : null,
        };
      }),
  }));
}

const ticksOf = (r: CoachingDetailDto): Tick[] =>
  r.checklist.flatMap((c) => c.items.filter((i) => i.isTicked).map((i) => ({ categoryId: c.categoryId, itemId: i.itemId, specifics: i.specifics })));

let nextAttachmentId = 300;
const attachment = (fileName: string, sizeBytes: number, createdAt: string): CoachingAttachmentDto =>
  ({ attachmentId: nextAttachmentId++, fileName, sizeBytes, createdAt });

function log(
  id: number, employeeId: number, supervisorId: number, date: string, signed: boolean, ticks: Tick[], extra: Partial<CoachingDetailDto> = {},
): CoachingDetailDto {
  const employee = person(employeeId)!;
  const supervisor = person(supervisorId);
  const supervisorName = supervisor ? nameOf(supervisor) : "Maria Santos";
  const at = `${date}T10:30:00`;
  return {
    id, employeeId, employeeFirstName: employee.first, employeeLastName: employee.last, employeeName: nameOf(employee),
    employeePosition: employee.position, departmentId: employee.departmentId,
    departmentName: DEPARTMENTS.find((d) => d.id === employee.departmentId)?.name,
    businessUnit: TEAMS[employee.departmentId]?.find((t) => t.id === employee.teamId)?.name,
    supervisorId, supervisorName, coachingDate: at, checklist: checklist(employee.departmentId, ticks),
    perfConcerns: "<p>Two audit errors on <strong>Nov 12</strong> and <strong>Nov 14</strong>:</p><ul><li>Wrong disposition code</li><li>Missed verification step</li></ul>",
    supervisorNotes: "<p>Reviewed both calls together. Agreed to re-read the verification checklist before each shift.</p>",
    employeeResponse: signed ? "<p>Understood. I missed the step under time pressure.</p>" : null,
    employeeCommitment: signed ? "<p>I will follow the checklist on every call.</p>" : null,
    attachments: [], status: signed ? "Completed" : "Pending", isSignedByEmployee: signed,
    createdAt: at, createdBy: supervisorId, version: at,
    signatures: [
      { role: "supervisor", signedByEmployeeId: supervisorId, signerName: supervisorName, signature: TINY_PNG, signedAt: at },
      ...(signed ? [{ role: "employee", signedByEmployeeId: employeeId, signerName: nameOf(employee), signature: TINY_PNG, signedAt: `${date}T15:00:00` }] : []),
    ],
    ...extra,
  };
}

// 52: Pending, by the fixture Admin (edit, delete, 2 PDFs); 51: Completed with a retired tick (Call Calibration);
// 50: about the fixture user (My records, Acknowledge); 49: migrated (Start/Stop/Continue, old attachment name);
// 48: about the fixture user, Completed.
let rows: CoachingDetailDto[] = [
  log(52, 2001, ME, "2026-11-24", false, [
    { categoryId: 1, itemId: 2 }, { categoryId: 1, itemId: 5, specifics: "Shadowed a senior agent on escalations" }, { categoryId: 2, itemId: 8 },
  ], { attachments: [attachment("Audit 2026-11-12.pdf", 482_113, "2026-11-24T10:30:00"), attachment("Call notes.pdf", 91_204, "2026-11-24T10:31:00")] }),
  log(51, 2003, ME, "2026-11-18", true, [{ categoryId: 1, itemId: 20 }, { categoryId: 3, itemId: 12 }],
    { attachments: [attachment("Incident report.pdf", 1_204_551, "2026-11-18T10:30:00")] }),
  log(50, ME, 3001, "2026-11-20", false, [{ categoryId: 4, itemId: 17 }, { categoryId: 4, itemId: 19, specifics: "Late logins" }]),
  log(49, 2002, 3001, "2025-08-04", true, [{ categoryId: 2, itemId: 6 }], {
    perfConcerns: "Monthly scorecard below target for July.", supervisorNotes: "Discussed AHT and hold time.",
    startDoing: "Use the call flow on every call.", stopDoing: "Long holds without checking in.", continueDoing: "Friendly greetings.",
    migratedAttachmentFileName: "July scorecard.pdf", departmentId: null,
  }),
  log(48, ME, 3001, "2026-10-02", true, [{ categoryId: 3, itemId: 13 }]),
];
let nextId = 53;

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) =>
  HttpResponse.json({ isSuccess: false, message, errors }, { status });
const notFound = (id: unknown) => fail(404, `CoachingSession with id ${String(id)} was not found.`);
const invalid = (errors: Record<string, string[]>) => fail(400, "One or more validation errors occurred.", errors);
const forbidden = () => fail(403, "You do not have permission to perform this action.");

/** HR holds no coaching permission (D2): the HR-only role, or an Admin previewing HR (whose writes the catch-all answers). */
function isHr(request: Request): boolean {
  return MOCK_ROLE === "hr" || (mockUser.canPreview && request.headers.get(PREVIEW_HEADER) === "HR_PERSONNEL");
}

const find = (id: unknown) => rows.find((r) => r.id === Number(id));

function listItem(r: CoachingDetailDto): CoachingListItemDto {
  return {
    id: r.id, employeeId: r.employeeId, employeeName: r.employeeName, employeePosition: r.employeePosition,
    supervisorId: r.supervisorId, supervisorName: r.supervisorName, departmentName: r.departmentName, coachingDate: r.coachingDate,
    categories: r.checklist.filter((c) => c.items.some((i) => i.isTicked)).map((c) => c.name), status: r.status,
  };
}

const SORT: Record<string, keyof CoachingListItemDto> = {
  CoachingDate: "coachingDate", EmployeeName: "employeeName", EmployeePosition: "employeePosition",
  SupervisorName: "supervisorName", DepartmentName: "departmentName", Status: "status",
};

function dashboardRows(departmentId?: number, businessUnitId?: number): CoachingDetailDto[] {
  return rows.filter((r) => {
    const p = person(r.employeeId);
    return (!departmentId || p?.departmentId === departmentId) && (!businessUnitId || p?.teamId === businessUnitId);
  });
}

function table(body: CoachingTableRequest): DataTableResponse<CoachingListItemDto> {
  const scoped = dashboardRows(body.departmentId, body.businessUnitId).map(listItem);
  const needle = body.search?.toLowerCase();
  const filtered = needle
    ? scoped.filter((r) => [r.employeeName, r.employeePosition, r.supervisorName, r.departmentName, r.status].some((t) => t?.toLowerCase().includes(needle)))
    : scoped;
  const key = SORT[body.sortColumn ?? ""] ?? "coachingDate";
  const sorted = [...filtered].sort((a, b) => String(a[key] ?? "").localeCompare(String(b[key] ?? "")) * (body.sortDirection === "desc" ? -1 : 1));
  const length = body.length > 0 ? Math.min(body.length, 500) : 10;
  return { draw: body.draw, recordsTotal: scoped.length, recordsFiltered: filtered.length, data: sorted.slice(body.start, body.start + length) };
}

/** The multipart body as the controller binds it: fields, `Ticks[i].*`, repeated `RemovedAttachmentIds`, `files`. */
function parse(body: FormData) {
  const ticks: Tick[] = [];
  body.forEach((value, key) => {
    const match = /^Ticks\[(\d+)\]\.(\w+)$/i.exec(key);
    if (!match || typeof value !== "string") return;
    const tick = (ticks[Number(match[1])] ??= { categoryId: 0, itemId: 0 });
    if (/^categoryid$/i.test(match[2])) tick.categoryId = Number(value);
    else if (/^itemid$/i.test(match[2])) tick.itemId = Number(value);
    else tick.specifics = value;
  });
  const text = (name: string) => (typeof body.get(name) === "string" ? (body.get(name) as string) : "");
  return {
    ticks, text,
    files: body.getAll("files").filter((f): f is File => f instanceof File),
    removed: body.getAll("RemovedAttachmentIds").map(Number),
  };
}

/** CoachingValidators + the service's tick (BR-CCH-002, BR-CCH-005) and file (BR-CCH-003) checks, as 400 keys. */
function validate(
  form: ReturnType<typeof parse>, departmentId: number | null | undefined, kept: readonly Tick[], liveAfter: number,
): Record<string, string[]> {
  const errors: Record<string, string[]> = {};
  form.ticks.forEach((tick, index) => {
    const item = ITEMS.find((i) => i.itemId === tick.itemId && i.categoryId === tick.categoryId);
    const wasKept = kept.some((k) => k.itemId === tick.itemId && k.categoryId === tick.categoryId);
    if (!item || (!offered(item, departmentId) && !wasKept)) {
      errors[`Ticks[${index}]`] = ["This checklist item is not available for this log. Reload the form."];
    } else if (item.others && !tick.specifics?.trim()) {
      const code = CATEGORIES.find((c) => c.categoryId === item.categoryId)?.code;
      errors[`Ticks[${index}].Specifics`] = [code === "FTC" ? COACHING_MESSAGES.othersGeneralCoaching : COACHING_MESSAGES.others];
    }
  });
  for (const field of CONCERN_FIELDS) {
    const problem = richTextProblem(form.text(field.name.charAt(0).toUpperCase() + field.name.slice(1)), COACHING_RICH_LIMITS, field.problems);
    if (problem) errors[field.name.charAt(0).toUpperCase() + field.name.slice(1)] = [problem];
  }
  const fileErrors = form.files.map((f) => fileProblem(f, FILE_PURPOSES.CoachingAttachment)).filter((p): p is string => p !== null);
  if (liveAfter > MAX_ATTACHMENTS) fileErrors.push(COACHING_MESSAGES.tooManyFiles);
  if (fileErrors.length > 0) errors.Files = fileErrors;
  return errors;
}

const toAttachments = (files: readonly File[]) => files.map((f) => attachment(f.name, f.size, manilaNow()));

export const coachingHandlers = [
  http.all(`${base}/*`, ({ request }) => (isHr(request) && request.method === "GET" ? forbidden() : undefined)),
  http.post(`${base}/table`, async ({ request }) => (isHr(request) ? forbidden() : ok(table((await request.json()) as CoachingTableRequest)))),
  http.get(`${base}/dashboard-summary`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const id = (name: string) => (params.get(name) ? Number(params.get(name)) : undefined);
    const list = dashboardRows(id("departmentId"), id("businessUnitId"));
    const summary: CoachingDashboardSummaryDto = {
      records: list.length, completed: list.filter((r) => r.status === "Completed").length, pending: list.filter((r) => r.status === "Pending").length,
    };
    return ok(summary);
  }),
  http.get(`${base}/mine`, () => ok(rows.filter((r) => r.employeeId === ME).map(listItem))),
  http.get(`${base}/templates`, () => ok(TEMPLATES)),
  http.get(`${base}/dropdowns/departments`, () => ok(DEPARTMENTS)),
  http.get(`${base}/dropdowns/business-units`, ({ request }) => ok(TEAMS[Number(new URL(request.url).searchParams.get("departmentId"))] ?? [])),
  http.get(`${base}/dropdowns/employees`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const department = Number(params.get("departmentId"));
    const team = params.get("businessUnitId") ? Number(params.get("businessUnitId")) : null;
    return ok<DropDownDto[]>(PEOPLE.filter((p) => p.id !== ME && p.departmentId === department && (team === null || p.teamId === team)).map((p) => ({ id: p.id, name: nameOf(p) })));
  }),
  http.get(`${base}/form`, ({ request }) => {
    const employeeId = Number(new URL(request.url).searchParams.get("employeeId"));
    if (employeeId === ME) return fail(409, "You cannot create a record about yourself.");
    const p = person(employeeId);
    if (!p) return fail(404, `Employee with id ${employeeId} was not found.`);
    const form: CoachingFormDto = {
      departmentId: p.departmentId, departmentName: DEPARTMENTS.find((d) => d.id === p.departmentId)?.name,
      categories: CATEGORIES.map((c) => ({
        ...c,
        items: ITEMS.filter((i) => i.categoryId === c.categoryId && offered(i, p.departmentId))
          .map((i) => ({ itemId: i.itemId, code: i.code, name: i.name, requiresExplanation: i.others === true })),
      })),
    };
    return ok(form);
  }),
  http.get(`${base}/:id/pdf`, ({ request, params }) => {
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const templateId = new URL(request.url).searchParams.get("templateId");
    if (templateId && !TEMPLATES.some((t) => t.templateId === Number(templateId))) return fail(409, "The chosen template is no longer available.");
    return new HttpResponse(PDF, {
      headers: { "Content-Type": "application/pdf", "Content-Disposition": `attachment; filename="C-${found.id}-${found.employeeLastName} ${found.employeeFirstName}.pdf"` },
    });
  }),
  http.get(`${base}/:id/attachments/:attachmentId`, ({ params }) => {
    const file = find(params.id)?.attachments.find((a) => a.attachmentId === Number(params.attachmentId));
    if (!file) return notFound(params.id); // scope first: another log's file is the same 404
    return new HttpResponse(PDF, { headers: { "Content-Type": "application/pdf", "Content-Disposition": `attachment; filename="${file.fileName}"` } });
  }),
  http.get(`${base}/:id`, ({ params }) => {
    const found = find(params.id);
    return found ? ok(found) : notFound(params.id);
  }),
  http.post(base, async ({ request }) => {
    if (isHr(request)) return forbidden();
    const form = parse(await request.formData());
    const employeeId = Number(form.text("EmployeeId"));
    const p = person(employeeId);
    const errors = validate(form, p?.departmentId, [], form.files.length);
    if (!(employeeId > 0)) errors.EmployeeId = [COACHING_MESSAGES.employeeRequired];
    const departmentId = form.text("DepartmentId");
    if (departmentId && p && Number(departmentId) !== p.departmentId) errors.DepartmentId = ["The employee's Campaign/Department has changed. Reload the form."];
    const signature = form.text("SupervisorSignature");
    const sig = signature ? signatureProblem(signature) : COACHING_MESSAGES.supervisorSignatureRequired;
    if (sig) errors.SupervisorSignature = [sig];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (employeeId === ME) return fail(409, "You cannot create a record about yourself.");
    if (!p) return fail(404, `Employee with id ${employeeId} was not found.`);
    const created = log(nextId++, employeeId, ME, manilaNow().slice(0, 10), false, form.ticks, {
      perfConcerns: form.text("PerfConcerns"), supervisorNotes: form.text("SupervisorNotes"), attachments: toAttachments(form.files),
      coachingDate: manilaNow(), createdAt: manilaNow(), version: manilaNow(),
    });
    created.signatures = [{ role: "supervisor", signedByEmployeeId: ME, signerName: nameOf(person(ME)!), signature, signedAt: manilaNow() }];
    rows = [created, ...rows];
    return ok(created, "Coaching form submitted successfully!");
  }),
  http.put(`${base}/:id`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    if (found.isSignedByEmployee) return fail(409, "This record has been signed by the employee and can no longer be edited.");
    const form = parse(await request.formData());
    const live = found.attachments.filter((a) => !form.removed.includes(a.attachmentId));
    const errors = validate(form, found.departmentId, ticksOf(found), live.length + form.files.length);
    if (form.removed.some((id) => !found.attachments.some((a) => a.attachmentId === id))) {
      errors.RemovedAttachmentIds = ["A supporting document to remove is not on this log. Reload the page."];
    }
    if (Object.keys(errors).length > 0) return invalid(errors);
    const updated: CoachingDetailDto = {
      ...found, checklist: checklist(found.departmentId, form.ticks), perfConcerns: form.text("PerfConcerns"),
      supervisorNotes: form.text("SupervisorNotes"), attachments: [...live, ...toAttachments(form.files)],
      version: manilaNow(), // every edit moves the version
    };
    rows = rows.map((r) => (r.id === found.id ? updated : r));
    return ok(updated, "Coaching log updated successfully.");
  }),
  http.delete(`${base}/:id`, ({ request, params }) => {
    if (isHr(request)) return forbidden();
    if (!find(params.id)) return notFound(params.id);
    rows = rows.filter((r) => r.id !== Number(params.id));
    return ok(undefined, "Coaching record deleted successfully.");
  }),
  http.post(`${base}/:id/acknowledge`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as AcknowledgeCoachingRequest;
    const errors: Record<string, string[]> = {};
    for (const field of ACKNOWLEDGE_FIELDS) {
      const problem = richTextProblem(body[field.name], COACHING_RICH_LIMITS, field.problems);
      if (problem) errors[field.name.charAt(0).toUpperCase() + field.name.slice(1)] = [problem];
    }
    const sig = body.signature ? signatureProblem(body.signature) : COACHING_MESSAGES.employeeSignatureRequired;
    if (sig) errors.Signature = [sig];
    if (!body.version) errors.Version = [RECORD_CHANGED_RELOAD];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (found.employeeId !== ME) return fail(409, "Only the employee this coaching log is about can acknowledge it.");
    if (found.isSignedByEmployee) return fail(409, "This record is completed and can no longer be signed.");
    if (body.version !== found.version) return fail(409, RECORD_CHANGED);
    const signed: CoachingDetailDto = {
      ...found, status: "Completed", isSignedByEmployee: true,
      employeeResponse: body.employeeResponse, employeeCommitment: body.employeeCommitment,
      signatures: [...found.signatures, { role: "employee", signedByEmployeeId: ME, signerName: found.employeeName, signature: body.signature, signedAt: manilaNow() }],
    };
    rows = rows.map((r) => (r.id === found.id ? signed : r));
    return ok(undefined, "Employee response submitted successfully!");
  }),
];
