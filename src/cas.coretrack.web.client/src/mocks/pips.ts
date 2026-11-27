import { HttpResponse, http } from "msw";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { PREVIEW_HEADER } from "@shared/coretrack/lib/preview";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { signatureProblem } from "@shared/coretrack/lib/signatureImage";
import { isBlankRich } from "@features/pips/lib/issues";
import { ISSUE_DETAILS_MESSAGES, ISSUE_MESSAGES, NOTE_MESSAGES, PIP_MESSAGES, PIP_RICH_LIMITS } from "@features/pips/lib/messages";
import { MAX_REVIEW_LENGTH, reviewLengthWeeks } from "@features/pips/lib/reviewLength";
import type {
  CreatePipCheckInRequest, CreatePipRequest, PipCheckInDto, PipDetailDto, PipFormDto, PipListItemDto, PipReviewObjectiveDto,
  PipSignatureDto, PipTableRequest, SignRequest, UpdatePipCheckInRequest, UpdatePipRequest,
} from "@features/pips/types";
import { MOCK_ROLE, mockUser } from "./fixtures";
import { DEPARTMENTS, PDF, PEOPLE, RECORD_CHANGED, RECORD_CHANGED_RELOAD, TEAMS, manilaNow, nameOf, person } from "./scorecards";

/**
 * Mirrors PipsController for UI work: the DTO shapes, the envelope, the 400 keys (`Issues[i].Issue`,
 * `Notes.{objectiveId}`, ...), 404 for a missing PIP, 409 for a refused action or a stale version, the per-viewer
 * flags, the stored status (BR-PIP-004) and HR's lack of any pip permission (403, decision D2). Shape only: scope,
 * the role table and rich-text sanitising are the server's; the contract is checked against the API.
 *
 * Dev walk-throughs only: `sessionStorage["coretrack.mock.pipActAs"] = "2001"` makes these handlers answer as that
 * employee (flags, My records, signing), so one browser can play the manager and then the employee. The client's
 * own signed-in user does not change.
 */
const ADMIN = mockUser.referenceId;
const viewer = () => Number(sessionStorage.getItem("coretrack.mock.pipActAs")) || ADMIN;
const base = "/api/pips";
const TINY_PNG = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAAKklEQVR42mNYLG9KEpImEdwkETCMOmjUQaMOGnXQqINGHTTqoFEH0ddBAM6X0y5MCo2lAAAAAElFTkSuQmCC";

const MANAGERS: DropDownDto[] = [
  { id: 3001, name: "Maria Santos" }, { id: 3002, name: "Jose Ramos" }, { id: ADMIN, name: "Template Developer" },
];
const managerName = (id?: number | null) => MANAGERS.find((m) => m.id === id)?.name ?? (id ? nameOf(person(id)!) : undefined);
const nameFor = (id: number) => (person(id) ? nameOf(person(id)!) : managerName(id));

/** Six active objectives (the old check-in template's six slots); names are mock data. */
const OBJECTIVES: PipReviewObjectiveDto[] = [
  "Attendance and Punctuality", "Quality of Work", "Productivity", "Schedule Adherence", "Professional Behavior", "Overall Performance",
].map((name, index) => ({ objectiveId: index + 1, name, displayOrder: index + 1 }));

interface StoredCheckIn extends Omit<PipCheckInDto, "canEdit" | "canDelete" | "canAcknowledge"> { createdBy: number }
type StoredPip = Omit<PipDetailDto, "checkIns" | "canEdit" | "canDelete" | "canAddCheckIn" | "canAcknowledge"> & { checkIns: StoredCheckIn[] };

const sig = (role: string, id: number, at: string): PipSignatureDto => ({ role, signedByEmployeeId: id, signerName: nameFor(id), signature: TINY_PNG, signedAt: at });

let nextCheckInId = 40;
function checkIn(managerId: number, date: string, notes?: string): StoredCheckIn {
  const at = `${date}T09:00:00`;
  return {
    checkInId: nextCheckInId++, checkInDate: date, weeklyCheckoutDate: date, evaluationStart: date, evaluationEnd: date,
    managerId, managerName: managerName(managerId), createdAt: at, createdBy: managerId, version: at,
    isSignedByEmployee: false,
    notes: OBJECTIVES.map((o) => ({ objectiveId: o.objectiveId, objectiveName: o.name, notes: notes ?? `<p>${o.name}: steady progress this week.</p>` })),
    signatures: [sig("Manager", managerId, at)],
  };
}

function pip(id: number, employeeId: number, creator: number, date: string, signed: boolean, checkIns: StoredCheckIn[], extra: Partial<StoredPip> = {}): StoredPip {
  const employee = person(employeeId)!;
  const at = `${date}T10:30:00`;
  const record: StoredPip = {
    id, employeeId, employeeFirstName: employee.first, employeeLastName: employee.last, employeeName: nameOf(employee),
    positionTitle: employee.position, businessUnit: TEAMS[employee.departmentId]?.find((t) => t.id === employee.teamId)?.name,
    departmentId: employee.departmentId, departmentName: DEPARTMENTS.find((d) => d.id === employee.departmentId)?.name,
    l1ManagerId: 3001, l1ManagerName: "Maria Santos", l1PositionTitle: "Team Lead", l2ManagerId: 3002, l2ManagerName: "Jose Ramos", l2PositionTitle: "Operations Manager",
    periodStart: "2026-12-01", periodEnd: "2026-12-11", reviewLength: 1.57, durationStart: "2026-12-01", durationEnd: "2027-02-28",
    firstMonthEndReview: "2026-12-31", secondMonthEndReview: "2027-01-31",
    issues: [
      { issueId: id * 10 + 1, issue: "<p>Attendance below target</p>", issueDetails: "<p>Three late logins in November:</p><ul><li>Nov 3</li><li>Nov 10</li><li>Nov 17</li></ul>" },
      { issueId: id * 10 + 2, issue: "<p>Quality score</p>", issueDetails: "<table><tbody><tr><td>Week</td><td>Score</td></tr><tr><td>1</td><td>78%</td></tr><tr><td>2</td><td>74%</td></tr></tbody></table>" },
    ],
    status: "Pending", isSignedByEmployee: signed, supervisorId: creator, supervisorName: nameFor(creator), createdAt: at, createdBy: creator, version: at,
    signatures: [sig("Supervisor", creator, at), ...(signed ? [sig("Employee", employeeId, `${date}T15:00:00`)] : [])],
    checkIns, ...extra,
  };
  return { ...record, status: completed(record) ? "Completed" : "Pending" };
}

/** BR-PIP-004: the PIP signed by the employee AND every live check-in signed. */
const completed = (r: StoredPip) => r.isSignedByEmployee && r.checkIns.every((c) => c.isSignedByEmployee);

/** BR-PIP-008 (FR I2): for delete, the PIP counts as signed when the employee signed it OR any live check-in. */
const hasEmployeeSignature = (r: StoredPip) => r.isSignedByEmployee || r.checkIns.some((c) => c.isSignedByEmployee);

/** SEC M1: PipRules.MaxCheckIns. */
const MAX_CHECK_INS = 26;

function signCheckIn(c: StoredCheckIn, employeeId: number, at: string): StoredCheckIn {
  return { ...c, isSignedByEmployee: true, version: at, signatures: [...c.signatures, sig("Employee", employeeId, at)] };
}

// 7: about Juan, by the fixture Admin, one unsigned check-in; 6: Completed (PIP and its check-in signed);
// 5: about the fixture user, two unsigned check-ins (Review and Sign); 4: about the fixture user, Completed;
// 3: signed by Ana but a check-in unsigned (Pending, no edit); legacy plain-text issues;
// 2: by Maria (3001), the PIP unsigned but its check-in signed by Carlo: acting as 3001, Edit yes, Delete no (FR I2).
let rows: StoredPip[] = [
  pip(7, 2001, ADMIN, "2026-11-24", false, [checkIn(ADMIN, "2026-12-05")]),
  pip(6, 2003, 3001, "2026-11-10", true, [signCheckIn(checkIn(3001, "2026-11-14"), 2003, "2026-11-15T09:00:00")]),
  pip(5, ADMIN, 3001, "2026-11-20", false, [checkIn(3001, "2026-11-21"), checkIn(3001, "2026-11-28")]),
  pip(4, ADMIN, 3001, "2026-10-01", true, [signCheckIn(checkIn(3001, "2026-10-08"), ADMIN, "2026-10-09T09:00:00")]),
  pip(3, 2002, 3001, "2025-07-15", true, [checkIn(3001, "2025-07-22", "Plain text note from the old portal.")], {
    issues: [{ issueId: 31, issue: "Late logins", issueDetails: "Logged in late 4 times in June.\nDiscussed on July 1." }],
    periodStart: "2025-07-15", periodEnd: "2025-08-15", reviewLength: 4.57,
  }),
  pip(2, 2003, 3001, "2026-11-05", false, [signCheckIn(checkIn(3001, "2026-11-07"), 2003, "2026-11-08T09:00:00")]),
];
let nextId = 8;

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) => HttpResponse.json({ isSuccess: false, message, errors }, { status });
const notFound = (id: unknown) => fail(404, `PipSession with id ${String(id)} was not found.`);
const invalid = (errors: Record<string, string[]>) => fail(400, "One or more validation errors occurred.", errors);
const forbidden = () => fail(403, "You do not have permission to perform this action.");
const isHr = (request: Request) => MOCK_ROLE === "hr" || (mockUser.canPreview && request.headers.get(PREVIEW_HEADER) === "HR_PERSONNEL");
const find = (id: unknown) => rows.find((r) => r.id === Number(id));
const save = (r: StoredPip) => { rows = rows.map((x) => (x.id === r.id ? { ...r, status: completed(r) ? "Completed" : "Pending" } : x)); return find(r.id)!; };

/** The caller's flags, as the server's PipAccess decides them (the fixture Admin is a record admin). */
function detail(r: StoredPip): PipDetailDto {
  const me = viewer();
  const subject = r.employeeId === me;
  const editor = !subject && (me === ADMIN || r.createdBy === me);
  return {
    ...r,
    canEdit: editor && !r.isSignedByEmployee,
    canDelete: !subject && (me === ADMIN || (r.createdBy === me && !hasEmployeeSignature(r))),
    canAddCheckIn: editor,
    canAcknowledge: subject && !r.isSignedByEmployee,
    checkIns: r.checkIns.map(({ createdBy: _createdBy, ...c }) => ({
      ...c,
      canEdit: editor && !c.isSignedByEmployee,
      canDelete: !subject && (me === ADMIN || (r.createdBy === me && !c.isSignedByEmployee)),
      canAcknowledge: subject && !c.isSignedByEmployee,
    })),
  };
}

function listItem(r: StoredPip): PipListItemDto {
  return {
    id: r.id, employeeId: r.employeeId, employeeName: r.employeeName, employeePosition: r.positionTitle, departmentName: r.departmentName,
    reportDate: r.createdAt, status: r.status, evaluatorId: r.createdBy, evaluatorName: r.supervisorName,
    hasEmployeeSignature: hasEmployeeSignature(r),
  };
}

const SORT: Record<string, keyof PipListItemDto> = {
  Id: "id", ReportDate: "reportDate", EmployeeName: "employeeName", EmployeePosition: "employeePosition",
  DepartmentName: "departmentName", Status: "status", EvaluatorName: "evaluatorName",
};

function dashboardRows(departmentId?: number, businessUnitId?: number): StoredPip[] {
  return rows.filter((r) => {
    const p = person(r.employeeId);
    return (!departmentId || p?.departmentId === departmentId) && (!businessUnitId || p?.teamId === businessUnitId);
  });
}

function table(body: PipTableRequest): DataTableResponse<PipListItemDto> {
  const scoped = dashboardRows(body.departmentId, body.businessUnitId).map(listItem);
  const needle = body.search?.toLowerCase();
  const filtered = needle
    ? scoped.filter((r) => [r.employeeName, r.employeePosition, r.evaluatorName, r.departmentName, r.status].some((t) => t?.toLowerCase().includes(needle)))
    : scoped;
  const key = SORT[body.sortColumn ?? ""] ?? "reportDate";
  const compare = (a: PipListItemDto, b: PipListItemDto) =>
    (key === "id" ? a.id - b.id : String(a[key] ?? "").localeCompare(String(b[key] ?? ""))) * (body.sortDirection === "desc" ? -1 : 1);
  const length = body.length > 0 ? Math.min(body.length, 500) : 10;
  return { draw: body.draw, recordsTotal: scoped.length, recordsFiltered: filtered.length, data: [...filtered].sort(compare).slice(body.start, body.start + length) };
}

/** PipValidators + PipContent, as 400 keys. */
function validatePip(body: UpdatePipRequest): Record<string, string[]> {
  const errors: Record<string, string[]> = {};
  const need = (value: unknown, key: string, message: string) => { if (!value) errors[key] = [message]; };
  need(body.l1ManagerId, "L1ManagerId", PIP_MESSAGES.l1ManagerRequired);
  need(body.l2ManagerId, "L2ManagerId", PIP_MESSAGES.l2ManagerRequired);
  need(body.periodStart, "PeriodStart", PIP_MESSAGES.periodStartRequired);
  need(body.periodEnd, "PeriodEnd", PIP_MESSAGES.periodEndRequired);
  if (body.periodStart && body.periodEnd && body.periodEnd < body.periodStart) errors.PeriodEnd = [PIP_MESSAGES.periodEndBeforeStart];
  else if ((reviewLengthWeeks(body.periodStart, body.periodEnd) ?? 0) > MAX_REVIEW_LENGTH) errors.PeriodEnd = [PIP_MESSAGES.periodTooLong];
  need(body.durationStart, "DurationStart", PIP_MESSAGES.durationStartRequired);
  need(body.durationEnd, "DurationEnd", PIP_MESSAGES.durationEndRequired);
  if (body.durationStart && body.durationEnd && body.durationEnd < body.durationStart) errors.DurationEnd = [PIP_MESSAGES.durationEndBeforeStart];
  need(body.firstMonthEndReview, "FirstMonthEndReview", PIP_MESSAGES.firstMonthReviewRequired);
  const issues = body.issues ?? [];
  if (issues.length > 20) errors.Issues = [PIP_MESSAGES.tooManyIssues];
  let complete = 0;
  issues.forEach((row, i) => {
    const [a, b] = [isBlankRich(row.issue), isBlankRich(row.issueDetails)];
    if (a && b) return;
    if (a) errors[`Issues[${i}].Issue`] = [PIP_MESSAGES.issueRequired];
    else if (b) errors[`Issues[${i}].IssueDetails`] = [PIP_MESSAGES.issueDetailsRequired];
    else {
      complete++;
      const p1 = richTextProblem(row.issue, PIP_RICH_LIMITS, ISSUE_MESSAGES.problems);
      const p2 = richTextProblem(row.issueDetails, PIP_RICH_LIMITS, ISSUE_DETAILS_MESSAGES.problems);
      if (p1) errors[`Issues[${i}].Issue`] = [p1];
      if (p2) errors[`Issues[${i}].IssueDetails`] = [p2];
    }
  });
  if (complete === 0 && !Object.keys(errors).some((k) => k.startsWith("Issues["))) errors.Issues = [PIP_MESSAGES.atLeastOneIssue];
  return errors;
}

/**
 * SEC L1: a NEW L1 / L2 (every value on create; on edit one that changed from `current`) must be in the manager
 * picker's set and must not be the PIP's subject; an unchanged value is kept (migrated PIPs). The server's texts.
 */
function managerErrors(body: UpdatePipRequest, subjectId: number, current?: StoredPip): Record<string, string[]> {
  const errors: Record<string, string[]> = {};
  const check = (id: number | null | undefined, was: number | null | undefined, key: string, label: string) => {
    if (!id || id === was) return;
    if (id === subjectId) errors[key] = [`The employee on the PIP cannot be their own ${label}.`];
    else if (!MANAGERS.some((m) => m.id === id)) errors[key] = [`Choose the ${label} from the list of Team Leads and Managers.`];
  };
  check(body.l1ManagerId, current?.l1ManagerId, "L1ManagerId", "L1 Manager");
  check(body.l2ManagerId, current?.l2ManagerId, "L2ManagerId", "L2 Manager");
  return errors;
}

function pipFields(body: UpdatePipRequest, id: number): Partial<StoredPip> {
  return {
    l1ManagerId: body.l1ManagerId, l1ManagerName: managerName(body.l1ManagerId), l2ManagerId: body.l2ManagerId, l2ManagerName: managerName(body.l2ManagerId),
    periodStart: body.periodStart, periodEnd: body.periodEnd, reviewLength: reviewLengthWeeks(body.periodStart, body.periodEnd),
    durationStart: body.durationStart, durationEnd: body.durationEnd, firstMonthEndReview: body.firstMonthEndReview,
    secondMonthEndReview: body.secondMonthEndReview || null,
    issues: body.issues.filter((r) => !(isBlankRich(r.issue) && isBlankRich(r.issueDetails))).map((r, i) => ({ issueId: id * 100 + i, ...r })),
  };
}

/** BR-PIP-003: the four dates and a note on exactly the expected objectives. */
function validateCheckIn(body: UpdatePipCheckInRequest, objectiveIds: readonly number[]): Record<string, string[]> {
  const errors: Record<string, string[]> = {};
  if (!body.checkInDate) errors.CheckInDate = [PIP_MESSAGES.checkInDateRequired];
  if (!body.weeklyCheckoutDate) errors.WeeklyCheckoutDate = [PIP_MESSAGES.weeklyCheckoutDateRequired];
  if (!body.evaluationStart) errors.EvaluationStart = [PIP_MESSAGES.evaluationStartRequired];
  if (!body.evaluationEnd) errors.EvaluationEnd = [PIP_MESSAGES.evaluationEndRequired];
  else if (body.evaluationStart && body.evaluationEnd < body.evaluationStart) errors.EvaluationEnd = [PIP_MESSAGES.evaluationEndBeforeStart];
  for (const id of objectiveIds) {
    const note = body.notes.find((n) => n.objectiveId === id);
    const problem = note ? richTextProblem(note.notes, PIP_RICH_LIMITS, NOTE_MESSAGES.problems) : PIP_MESSAGES.noteRequired;
    if (problem) errors[`Notes.${id}`] = [problem];
  }
  for (const note of body.notes) {
    if (!objectiveIds.includes(note.objectiveId)) errors[`Notes.${note.objectiveId}`] = ["This review objective is not available on this check-in. Reload the form."];
  }
  return errors;
}

const notesOf = (body: UpdatePipCheckInRequest, names: (id: number) => string | null | undefined) =>
  body.notes.map((n) => ({ objectiveId: n.objectiveId, objectiveName: names(n.objectiveId), notes: n.notes }));

function signatureErrors(signature: string | null | undefined, key: string, required: string) {
  const problem = signature ? signatureProblem(signature) : required;
  return problem ? { [key]: [problem] } : {};
}

export const pipHandlers = [
  http.all(`${base}/*`, ({ request }) => (isHr(request) && request.method === "GET" ? forbidden() : undefined)),
  http.post(`${base}/table`, async ({ request }) => (isHr(request) ? forbidden() : ok(table((await request.json()) as PipTableRequest)))),
  http.get(`${base}/dashboard-summary`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const id = (name: string) => (params.get(name) ? Number(params.get(name)) : undefined);
    const list = dashboardRows(id("departmentId"), id("businessUnitId"));
    return ok({ records: list.length, completed: list.filter((r) => r.status === "Completed").length, pending: list.filter((r) => r.status === "Pending").length });
  }),
  http.get(`${base}/mine`, () => ok(rows.filter((r) => r.employeeId === viewer()).map(listItem))),
  http.get(`${base}/form`, () => ok<PipFormDto>({ defaultIssueCount: 4, maxIssues: 20, reviewObjectives: OBJECTIVES })),
  http.get(`${base}/dropdowns/departments`, () => ok(DEPARTMENTS)),
  http.get(`${base}/dropdowns/business-units`, ({ request }) => ok(TEAMS[Number(new URL(request.url).searchParams.get("departmentId"))] ?? [])),
  http.get(`${base}/dropdowns/employees`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const department = Number(params.get("departmentId"));
    const team = params.get("businessUnitId") ? Number(params.get("businessUnitId")) : null;
    return ok<DropDownDto[]>(PEOPLE.filter((p) => p.id !== viewer() && p.departmentId === department && (team === null || p.teamId === team)).map((p) => ({ id: p.id, name: nameOf(p) })));
  }),
  http.get(`${base}/dropdowns/managers`, () => ok(MANAGERS)),
  http.get(`${base}/:id/pdf`, ({ params }) => {
    const found = find(params.id);
    if (!found) return notFound(params.id);
    return new HttpResponse(PDF, { headers: { "Content-Type": "application/pdf", "Content-Disposition": `attachment; filename="PIP-${found.id}.pdf"` } });
  }),
  http.get(`${base}/:id`, ({ params }) => {
    const found = find(params.id);
    return found ? ok(detail(found)) : notFound(params.id);
  }),
  http.post(base, async ({ request }) => {
    if (isHr(request)) return forbidden();
    const body = (await request.json()) as CreatePipRequest;
    const errors = { ...validatePip(body), ...signatureErrors(body.supervisorSignature, "SupervisorSignature", PIP_MESSAGES.supervisorSignatureRequired) };
    if (!(body.employeeId > 0)) errors.EmployeeId = [PIP_MESSAGES.employeeRequired];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (body.employeeId === viewer()) return fail(409, "You cannot create a record about yourself.");
    if (!person(body.employeeId)) return fail(404, `Employee with id ${body.employeeId} was not found.`);
    const managers = managerErrors(body, body.employeeId);
    if (Object.keys(managers).length > 0) return invalid(managers);
    const now = manilaNow();
    const id = nextId++;
    const created: StoredPip = {
      ...pip(id, body.employeeId, viewer(), now.slice(0, 10), false, []), ...pipFields(body, id),
      createdAt: now, version: now, signatures: [{ role: "Supervisor", signedByEmployeeId: viewer(), signerName: nameFor(viewer()), signature: body.supervisorSignature, signedAt: now }],
    };
    rows = [created, ...rows];
    return ok(detail(created), "PIP submitted successfully!");
  }),
  http.put(`${base}/:id`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as UpdatePipRequest;
    const errors = validatePip(body);
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (!detail(found).canEdit) return fail(409, "This record has been signed by the employee and can no longer be edited.");
    const managers = managerErrors(body, found.employeeId, found);
    if (Object.keys(managers).length > 0) return invalid(managers);
    return ok(detail(save({ ...found, ...pipFields(body, found.id), version: manilaNow() })), "PIP updated successfully.");
  }),
  http.delete(`${base}/:id`, ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    if (!detail(found).canDelete) return fail(409, "This PIP has been signed by the employee. Only a record admin can delete it.");
    rows = rows.filter((r) => r.id !== found.id);
    return ok(undefined, "PIP record deleted successfully.");
  }),
  http.post(`${base}/:id/acknowledge`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as SignRequest;
    const errors: Record<string, string[]> = signatureErrors(body.signature, "Signature", PIP_MESSAGES.employeeSignatureRequired);
    if (!body.version) errors.Version = [RECORD_CHANGED_RELOAD];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (found.employeeId !== viewer()) return fail(409, "Only the employee this PIP is about can sign it.");
    if (found.isSignedByEmployee) return fail(409, "This PIP has already been signed.");
    if (body.version !== found.version) return fail(409, RECORD_CHANGED);
    const now = manilaNow();
    save({ ...found, isSignedByEmployee: true, version: now, signatures: [...found.signatures, { ...sig("Employee", viewer(), now), signature: body.signature }] });
    return ok(undefined, "PIP signed successfully!");
  }),
  http.post(`${base}/:id/check-ins`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as CreatePipCheckInRequest;
    const errors = {
      ...validateCheckIn(body, OBJECTIVES.map((o) => o.objectiveId)),
      ...signatureErrors(body.managerSignature, "ManagerSignature", PIP_MESSAGES.managerSignatureRequired),
    };
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (!detail(found).canAddCheckIn) return fail(409, "Only a record admin or the PIP's creator can add a weekly check-in.");
    // BR-PIP-003 (FR I3) and SEC M1, as PipCheckInService.AddAsync.
    if (OBJECTIVES.length === 0) return fail(409, "No review objectives are configured. Ask an administrator to set them up.");
    if (found.checkIns.length >= MAX_CHECK_INS) return fail(409, `This PIP already has the maximum of ${MAX_CHECK_INS} weekly check-ins.`);
    const now = manilaNow();
    const added: StoredCheckIn = {
      checkInId: nextCheckInId++, checkInDate: body.checkInDate, weeklyCheckoutDate: body.weeklyCheckoutDate,
      evaluationStart: body.evaluationStart, evaluationEnd: body.evaluationEnd, managerId: viewer(), managerName: nameFor(viewer()),
      createdAt: now, createdBy: viewer(), version: now, isSignedByEmployee: false,
      notes: notesOf(body, (id) => OBJECTIVES.find((o) => o.objectiveId === id)?.name),
      signatures: [{ role: "Manager", signedByEmployeeId: viewer(), signerName: nameFor(viewer()), signature: body.managerSignature, signedAt: now }],
    };
    // A new check-in sets a Completed PIP back to Pending, and moves the PIP's version.
    return ok(detail(save({ ...found, version: now, checkIns: [...found.checkIns, added] })), "Weekly check-in saved successfully!");
  }),
  http.put(`${base}/:id/check-ins/:checkInId`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    const current = found?.checkIns.find((c) => c.checkInId === Number(params.checkInId));
    if (!found || !current) return notFound(params.id);
    const body = (await request.json()) as UpdatePipCheckInRequest;
    const errors = validateCheckIn(body, current.notes.map((n) => n.objectiveId));
    if (Object.keys(errors).length > 0) return invalid(errors);
    // BR-PIP-005: the same rule as DELETE, from the detail's per-check-in flag (Admin/OM/BPM or the PIP's creator,
    // until the employee signs this check-in).
    if (!detail(found).checkIns.find((c) => c.checkInId === current.checkInId)?.canEdit) {
      return fail(409, current.isSignedByEmployee
        ? "This check-in has been signed by the employee and can no longer be edited."
        : "Only a record admin or the PIP's creator can edit this weekly check-in.");
    }
    const now = manilaNow();
    const edited: StoredCheckIn = {
      ...current, checkInDate: body.checkInDate, weeklyCheckoutDate: body.weeklyCheckoutDate, evaluationStart: body.evaluationStart,
      evaluationEnd: body.evaluationEnd, version: now, notes: notesOf(body, (id) => current.notes.find((n) => n.objectiveId === id)?.objectiveName),
    };
    // Server parity: a check-in edit moves the check-in's version only, not the PIP's.
    return ok(detail(save({ ...found, checkIns: found.checkIns.map((c) => (c.checkInId === current.checkInId ? edited : c)) })), "Check-in updated successfully.");
  }),
  http.post(`${base}/:id/check-ins/:checkInId/acknowledge`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    const current = found?.checkIns.find((c) => c.checkInId === Number(params.checkInId));
    if (!found || !current) return notFound(params.id);
    const body = (await request.json()) as SignRequest;
    const errors: Record<string, string[]> = signatureErrors(body.signature, "Signature", PIP_MESSAGES.employeeSignatureRequired);
    if (!body.version) errors.Version = [RECORD_CHANGED_RELOAD];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (found.employeeId !== viewer()) return fail(409, "Only the employee this PIP is about can sign its check-ins.");
    if (current.isSignedByEmployee) return fail(409, "This check-in has already been signed.");
    if (body.version !== current.version) return fail(409, RECORD_CHANGED);
    const now = manilaNow();
    const signed = { ...signCheckIn(current, viewer(), now), signatures: [...current.signatures, { ...sig("Employee", viewer(), now), signature: body.signature }] };
    save({ ...found, version: now, checkIns: found.checkIns.map((c) => (c.checkInId === current.checkInId ? signed : c)) });
    return ok(undefined, "Weekly check-in signed successfully!");
  }),
  http.delete(`${base}/:id/check-ins/:checkInId`, ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    const current = found?.checkIns.find((c) => c.checkInId === Number(params.checkInId));
    if (!found || !current) return notFound(params.id);
    if (!detail(found).checkIns.find((c) => c.checkInId === current.checkInId)?.canDelete) {
      return fail(409, "This check-in has been signed by the employee. Only a record admin can delete it.");
    }
    save({ ...found, version: manilaNow(), checkIns: found.checkIns.filter((c) => c.checkInId !== current.checkInId) });
    return ok(undefined, "Weekly check-in deleted successfully.");
  }),
];
