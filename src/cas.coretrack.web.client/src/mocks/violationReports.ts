import { HttpResponse, http } from "msw";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { PREVIEW_HEADER } from "@shared/coretrack/lib/preview";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { signatureProblem } from "@shared/coretrack/lib/signatureImage";
import { EMPLOYEE_COMMENTS_FIELD, OVR_MESSAGES, OVR_RICH_LIMITS, OVR_RULES, WRITE_UP_FIELDS } from "@features/violationReports/lib/messages";
import type {
  AcknowledgeOvrRequest, CreateOvrRequest, OvrCascadeDto, OvrDetailDto, OvrListItemDto, OvrSignatureDto, OvrTableRequest,
  SupervisorSignOvrRequest, UpdateOvrRequest,
} from "@features/violationReports/types";
import { MOCK_ROLE, mockUser } from "./fixtures";
import { DEPARTMENTS, PDF, PEOPLE, RECORD_CHANGED, RECORD_CHANGED_RELOAD, TEAMS, manilaNow, nameOf, person } from "./scorecards";

/**
 * Mirrors ViolationReportsController for UI work: the DTO shapes, the envelope, the cascade (`OvrCascade.Options`
 * and `Resolve`, BR-OVR-001), the 400 keys (`Violations[i].Specifics`, `OffenseLevelIds[i]`, `TeamLeadIds`, ...),
 * 404 for a missing report, 409 for a refused action or a stale version, the per-viewer flags, the stored status
 * (BR-OVR-004: both signatures) and HR's lack of any ovr permission (403). Shape only: scope, the role table and
 * rich-text sanitising are the server's; the contract is checked against the API.
 *
 * Dev walk-throughs: `sessionStorage["coretrack.mock.ovrActAs"] = "2001"` makes these handlers answer as that
 * employee (flags, My records, signing), so one browser can play the supervisor and then the employee.
 */
const ADMIN = mockUser.referenceId;
const viewer = () => Number(sessionStorage.getItem("coretrack.mock.ovrActAs")) || ADMIN;
const base = "/api/violation-reports";
const TINY_PNG = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAAKklEQVR42mNYLG9KEpImEdwkETCMOmjUQaMOGnXQqINGHTTqoFEH0ddBAM6X0y5MCo2lAAAAAElFTkSuQmCC";

const TEAM_LEADS: DropDownDto[] = [
  { id: 3001, name: "Maria Santos" }, { id: 3002, name: "Jose Ramos" }, { id: 3003, name: "Liza Cruz" },
];
const nameFor = (id: number) => (person(id) ? nameOf(person(id)!) : TEAM_LEADS.find((t) => t.id === id)?.name);

// ---- setup (stand-in for the OPS General Standards of Conduct data, BR-OVR-008) ----
// 1 House Rules -> Moderate, Serious; 2 Attendance -> Minor, Moderate, Extreme; 3 Training Code of Conduct has NO level
// mapped (every level is offered, every item of a ticked level, and every sanction: the fallback); 4 "Others" asks
// "Please specify" and is unmapped too.
const VIOLATIONS = [
  { id: 1, name: "Ops House Rules", requiresExplanation: false },
  { id: 2, name: "Attendance and Punctuality", requiresExplanation: false },
  { id: 3, name: "Training Code of Conduct", requiresExplanation: false },
  { id: 4, name: "Others", requiresExplanation: true },
];
const LEVELS = [{ id: 1, name: "Minor" }, { id: 2, name: "Moderate" }, { id: 3, name: "Serious" }, { id: 4, name: "Extreme" }];
const LEVEL_MAP: [number, number][] = [[1, 2], [1, 3], [2, 1], [2, 2], [2, 4]];
const ITEMS = [
  { id: 11, violationId: 1, levelId: 2, name: "Loitering on the production floor", requiresExplanation: false },
  { id: 12, violationId: 1, levelId: 3, name: "Sleeping during shift", requiresExplanation: false },
  { id: 13, violationId: 1, levelId: 3, name: "Use of a mobile phone on the floor", requiresExplanation: false },
  { id: 21, violationId: 2, levelId: 1, name: "Late login (under 15 minutes)", requiresExplanation: false },
  { id: 22, violationId: 2, levelId: 2, name: "Repeated late logins in one month", requiresExplanation: false },
  { id: 24, violationId: 2, levelId: 4, name: "No call, no show (3 days)", requiresExplanation: false },
  { id: 91, violationId: null, levelId: 2, name: "Others", requiresExplanation: true },
  { id: 92, violationId: null, levelId: 3, name: "Others", requiresExplanation: true },
];
const SANCTIONS = [
  { id: 1, name: "Verbal Warning" }, { id: 2, name: "Written Warning" }, { id: 3, name: "Final Written Warning" },
  { id: 4, name: "Suspension" }, { id: 5, name: "Termination" },
];
const SANCTION_MAP: [number, number, number][] = [
  [1, 2, 1], [1, 2, 2], [1, 3, 2], [1, 3, 3], [2, 1, 1], [2, 2, 2], [2, 4, 4], [2, 4, 5],
];

/** `OvrCascade.LevelsFor`. */
function levelsFor(violationIds: readonly number[]) {
  if (violationIds.length === 0) return [];
  if (violationIds.some((v) => !LEVEL_MAP.some(([mv]) => mv === v))) return LEVELS;
  return LEVELS.filter((l) => LEVEL_MAP.some(([mv, ml]) => ml === l.id && violationIds.includes(mv)));
}

/** `OvrCascade.ItemsFor`. */
function itemsFor(violationIds: readonly number[], levelId: number) {
  if (violationIds.length === 0) return [];
  const ofLevel = ITEMS.filter((i) => i.levelId === levelId);
  if (violationIds.some((v) => !LEVEL_MAP.some(([mv, ml]) => mv === v && ml === levelId))) return ofLevel;
  return ofLevel.filter((i) => i.requiresExplanation || (i.violationId !== null && violationIds.includes(i.violationId)));
}

/** `OvrCascade.SanctionsFor`. */
function sanctionsFor(violationIds: readonly number[], levelIds: readonly number[]) {
  if (violationIds.length === 0 || levelIds.length === 0) return [];
  const pairs = violationIds.flatMap((v) => levelIds.map((l) => [v, l] as const));
  const mapped = (v: number, l: number) => SANCTION_MAP.filter(([mv, ml]) => mv === v && ml === l).map(([, , s]) => s);
  if (pairs.some(([v, l]) => mapped(v, l).length === 0)) return SANCTIONS;
  return SANCTIONS.filter((s) => pairs.some(([v, l]) => mapped(v, l).includes(s.id)));
}

/** `OvrCascade.Options` (GET /cascade). */
function options(violationIds: number[], levelIds: number[]): OvrCascadeDto {
  const levels = levelsFor(violationIds);
  const ticked = levels.filter((l) => levelIds.includes(l.id));
  return {
    violations: VIOLATIONS.map((v) => ({ violationTypeId: v.id, name: v.name, requiresExplanation: v.requiresExplanation })),
    offenseLevels: levels.map((l) => ({ offenseLevelId: l.id, name: l.name })),
    offenseItemGroups: ticked.map((l) => ({
      offenseLevelId: l.id, offenseLevelName: l.name,
      items: itemsFor(violationIds, l.id).map((i) => ({ offenseItemId: i.id, name: i.name, requiresExplanation: i.requiresExplanation })),
    })),
    sanctions: sanctionsFor(violationIds, ticked.map((l) => l.id)).map((s) => ({ sanctionTypeId: s.id, name: s.name })),
  };
}

type Ticks = Pick<OvrDetailDto, "violations" | "offenseLevels" | "offenseItems" | "sanctions">;

/** `OvrCascade.Resolve` (every setup row is active here, so kept ticks need no exemption): 400 keyed to the tick. */
function resolve(body: UpdateOvrRequest, errors: Record<string, string[]>): Ticks {
  const violations: Ticks["violations"] = [];
  body.violations.forEach((tick, i) => {
    const v = VIOLATIONS.find((x) => x.id === tick.violationTypeId);
    if (!v || violations.some((x) => x.violationTypeId === v.id)) { errors[`Violations[${i}]`] = ["This violation is not available. Reload the form."]; return; }
    if (v.requiresExplanation && !tick.specifics?.trim()) { errors[`Violations[${i}].Specifics`] = [OVR_MESSAGES.specificsRequired]; return; }
    violations.push({ violationTypeId: v.id, violationName: v.name, specifics: v.requiresExplanation ? tick.specifics?.trim() : undefined });
  });
  const ids = violations.map((v) => v.violationTypeId);
  const offered = levelsFor(ids).map((l) => l.id);
  const levels: number[] = [];
  body.offenseLevelIds.forEach((id, i) => {
    if (!offered.includes(id) || levels.includes(id)) { errors[`OffenseLevelIds[${i}]`] = ["This offense level is not offered for the ticked violations."]; return; }
    // Ruling R14: a ticked level needs a policy violation under it.
    if (!body.offenseItems.some((t) => ITEMS.find((x) => x.id === t.offenseItemId)?.levelId === id)) { errors[`OffenseLevelIds[${i}]`] = [OVR_MESSAGES.levelWithoutItem]; return; }
    levels.push(id);
  });
  const items: Ticks["offenseItems"] = [];
  body.offenseItems.forEach((tick, i) => {
    const item = ITEMS.find((x) => x.id === tick.offenseItemId);
    if (!item || !levels.includes(item.levelId) || !itemsFor(ids, item.levelId).includes(item) || items.some((x) => x.offenseItemId === item.id)) {
      errors[`OffenseItems[${i}]`] = ["This policy violation is not offered for the ticked violations and offense levels."]; return;
    }
    if (item.requiresExplanation && !tick.specifics?.trim()) { errors[`OffenseItems[${i}].Specifics`] = [OVR_MESSAGES.specificsRequired]; return; }
    const level = LEVELS.find((l) => l.id === item.levelId)!;
    items.push({ offenseItemId: item.id, offenseName: item.name, offenseLevelId: level.id, offenseLevelName: level.name, specifics: item.requiresExplanation ? tick.specifics?.trim() : undefined });
  });
  const offeredSanctions = sanctionsFor(ids, levels).map((s) => s.id);
  const sanctions: Ticks["sanctions"] = [];
  body.sanctionTypeIds.forEach((id, i) => {
    if (!offeredSanctions.includes(id) || sanctions.some((s) => s.sanctionTypeId === id)) { errors[`SanctionTypeIds[${i}]`] = ["This sanction is not offered for the ticked violations and offense levels."]; return; }
    sanctions.push({ sanctionTypeId: id, sanctionName: SANCTIONS.find((s) => s.id === id)!.name });
  });
  const offenseLevels = [...new Set(items.map((i) => i.offenseLevelId!))].map((id) => ({ offenseLevelId: id, offenseLevelName: LEVELS.find((l) => l.id === id)!.name }));
  return { violations, offenseLevels, offenseItems: items, sanctions };
}

/** `OvrValidation.ReportFields` + `OvrContent.WriteUps` + the team-lead checks of `OvrService.TeamLeadsAsync`. */
function validate(body: UpdateOvrRequest, subjectId: number, currentLeads: readonly number[]): { errors: Record<string, string[]>; ticks: Ticks } {
  const errors: Record<string, string[]> = {};
  const leads = body.teamLeadIds ?? [];
  if (leads.length < 1 || leads.some((id) => !(id > 0))) errors.TeamLeadIds = [OVR_MESSAGES.teamLeadRequired];
  else if (leads.length > OVR_RULES.maxTeamLeads) errors.TeamLeadIds = [OVR_MESSAGES.tooManyTeamLeads];
  else if (new Set(leads).size !== leads.length) errors.TeamLeadIds = [OVR_MESSAGES.teamLeadRepeated];
  else if (leads.includes(subjectId)) errors.TeamLeadIds = [OVR_MESSAGES.teamLeadIsSubject];
  else if (leads.some((id) => !currentLeads.includes(id) && !TEAM_LEADS.some((t) => t.id === id))) {
    errors.TeamLeadIds = ["Choose the team lead from the list of Team Leads and Managers."];
  }
  for (const spec of WRITE_UP_FIELDS) {
    const problem = richTextProblem(body[spec.name], OVR_RICH_LIMITS, spec.problems);
    if (problem) errors[spec.name.charAt(0).toUpperCase() + spec.name.slice(1)] = [problem];
  }
  return { errors, ticks: resolve(body, errors) };
}

type StoredOvr = Omit<OvrDetailDto, "canEdit" | "canDelete" | "canAcknowledge" | "canSupervisorSign">;

const sig = (role: string, id: number, at: string): OvrSignatureDto => ({ role, signedByEmployeeId: id, signerName: nameFor(id), signature: TINY_PNG, signedAt: at });

function ovr(id: number, employeeId: number, creator: number, date: string, signedBy: { supervisor: boolean; employee: boolean }, ticks: Ticks): StoredOvr {
  const employee = person(employeeId)!;
  const at = `${date}T10:30:00`;
  const record: StoredOvr = {
    id, employeeId, employeeName: nameOf(employee), positionTitle: employee.position,
    departmentId: employee.departmentId, departmentName: DEPARTMENTS.find((d) => d.id === employee.departmentId)?.name,
    teamLeads: [{ employeeId: 3001, name: "Maria Santos" }],
    ...ticks,
    discussionSummary: "<p>Discussed the incident on the floor with the employee and the team lead.</p>",
    violationSummary: "<p>Observed during the 2:00 PM shift:</p><ul><li>Away from the station for 25 minutes</li><li>No break logged</li></ul>",
    supervisorCommentsCommitments: "<p>I will check in daily for the next two weeks.</p>",
    additionalNotes: "<table><tbody><tr><td>Follow-up</td><td>Date</td></tr><tr><td>First review</td><td>December 15</td></tr></tbody></table>",
    employeeCommentsCommitments: signedBy.employee ? "<p>I understand and will follow the house rules.</p>" : undefined,
    status: "Pending", isSignedByEmployee: signedBy.employee, isSignedBySupervisor: signedBy.supervisor,
    supervisorId: creator, supervisorName: nameFor(creator), createdAt: at, createdBy: creator, version: at,
    signatures: [
      ...(signedBy.supervisor ? [sig("Supervisor", creator, at)] : []),
      ...(signedBy.employee ? [sig("Employee", employeeId, `${date}T15:00:00`)] : []),
    ],
  };
  return { ...record, status: completed(record) ? "Completed" : "Pending" };
}

/** BR-OVR-004: Completed only with both signatures. */
const completed = (r: StoredOvr) => r.isSignedByEmployee && r.isSignedBySupervisor;

const houseRules = (): Ticks => resolve(
  { teamLeadIds: [], violations: [{ violationTypeId: 1 }], offenseLevelIds: [3], offenseItems: [{ offenseItemId: 12 }, { offenseItemId: 92, specifics: "Left the floor without notice" }], sanctionTypeIds: [2], discussionSummary: "", violationSummary: "", supervisorCommentsCommitments: "", additionalNotes: "" },
  {},
);
const attendance = (): Ticks => resolve(
  { teamLeadIds: [], violations: [{ violationTypeId: 2 }], offenseLevelIds: [1], offenseItems: [{ offenseItemId: 21 }], sanctionTypeIds: [1], discussionSummary: "", violationSummary: "", supervisorCommentsCommitments: "", additionalNotes: "" },
  {},
);

// 4: about Juan, by the fixture Admin, no signature yet (edit, Sign as Supervisor); 3: about Ana by Maria, signed by Ana
// only (locked, Pending: Admin can still Sign as Supervisor); 2: about Carlo, Completed; 1: about the fixture user,
// signed by Maria (My records: Review and Sign).
let rows: StoredOvr[] = [
  ovr(4, 2001, ADMIN, "2026-11-28", { supervisor: false, employee: false }, houseRules()),
  ovr(3, 2002, 3001, "2026-11-20", { supervisor: false, employee: true }, attendance()),
  ovr(2, 2003, 3001, "2026-11-10", { supervisor: true, employee: true }, houseRules()),
  ovr(1, ADMIN, 3001, "2026-11-25", { supervisor: true, employee: false }, attendance()),
];
let nextId = 5;

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) => HttpResponse.json({ isSuccess: false, message, errors }, { status });
const notFound = (id: unknown) => fail(404, `OvrViolationReport with id ${String(id)} was not found.`);
const invalid = (errors: Record<string, string[]>) => fail(400, "One or more validation errors occurred.", errors);
const forbidden = () => fail(403, "You do not have permission to perform this action.");
const isHr = (request: Request) => MOCK_ROLE === "hr" || (mockUser.canPreview && request.headers.get(PREVIEW_HEADER) === "HR_PERSONNEL");
const find = (id: unknown) => rows.find((r) => r.id === Number(id));
const save = (r: StoredOvr) => { rows = rows.map((x) => (x.id === r.id ? { ...r, status: completed(r) ? "Completed" : "Pending" } : x)); return find(r.id)!; };

/** The caller's flags, as the server's OvrAccess decides them (the fixture Admin is a record admin). */
function detail(r: StoredOvr): OvrDetailDto {
  const me = viewer();
  const subject = r.employeeId === me;
  const editor = !subject && (me === ADMIN || r.createdBy === me);
  return {
    ...r,
    canEdit: editor && !r.isSignedByEmployee,
    canDelete: !subject && (me === ADMIN || (r.createdBy === me && !r.isSignedByEmployee)),
    canAcknowledge: subject && !r.isSignedByEmployee,
    canSupervisorSign: editor && r.status === "Pending" && !r.isSignedBySupervisor,
  };
}

function listItem(r: StoredOvr): OvrListItemDto {
  return {
    id: r.id, employeeId: r.employeeId, employeeName: r.employeeName, employeePosition: r.positionTitle, departmentName: r.departmentName,
    reportDate: r.createdAt, status: r.status, evaluatorId: r.createdBy, evaluatorName: r.supervisorName,
    hasEmployeeSignature: r.isSignedByEmployee, hasSupervisorSignature: r.isSignedBySupervisor,
  };
}

const SORT: Record<string, keyof OvrListItemDto> = {
  Id: "id", ReportDate: "reportDate", EmployeeName: "employeeName", EmployeePosition: "employeePosition",
  DepartmentName: "departmentName", Status: "status", EvaluatorName: "evaluatorName",
};

function dashboardRows(departmentId?: number, businessUnitId?: number): StoredOvr[] {
  return rows.filter((r) => {
    const p = person(r.employeeId);
    return (!departmentId || p?.departmentId === departmentId) && (!businessUnitId || p?.teamId === businessUnitId);
  });
}

function table(body: OvrTableRequest): DataTableResponse<OvrListItemDto> {
  const scoped = dashboardRows(body.departmentId, body.businessUnitId).map(listItem);
  const needle = body.search?.toLowerCase();
  const filtered = needle
    ? scoped.filter((r) => [r.employeeName, r.employeePosition, r.evaluatorName, r.departmentName, r.status].some((t) => t?.toLowerCase().includes(needle)))
    : scoped;
  const key = SORT[body.sortColumn ?? ""] ?? "reportDate";
  const compare = (a: OvrListItemDto, b: OvrListItemDto) =>
    (key === "id" ? a.id - b.id : String(a[key] ?? "").localeCompare(String(b[key] ?? ""))) * (body.sortDirection === "desc" ? -1 : 1);
  const length = body.length > 0 ? Math.min(body.length, 500) : 10;
  return { draw: body.draw, recordsTotal: scoped.length, recordsFiltered: filtered.length, data: [...filtered].sort(compare).slice(body.start, body.start + length) };
}

const ids = (params: URLSearchParams, name: string) => params.getAll(name).map(Number).filter((n) => n > 0);
const signatureErrors = (signature: string | null | undefined, key: string, required: string) => {
  const problem = signature ? signatureProblem(signature) : required;
  return problem ? { [key]: [problem] } : {};
};

export const ovrHandlers = [
  http.all(`${base}/*`, ({ request }) => (isHr(request) && request.method === "GET" ? forbidden() : undefined)),
  http.post(`${base}/table`, async ({ request }) => (isHr(request) ? forbidden() : ok(table((await request.json()) as OvrTableRequest)))),
  http.get(`${base}/dashboard-summary`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const id = (name: string) => (params.get(name) ? Number(params.get(name)) : undefined);
    const list = dashboardRows(id("departmentId"), id("businessUnitId"));
    return ok({ records: list.length, completed: list.filter((r) => r.status === "Completed").length, pending: list.filter((r) => r.status === "Pending").length });
  }),
  http.get(`${base}/mine`, () => ok(rows.filter((r) => r.employeeId === viewer()).map(listItem))),
  http.get(`${base}/cascade`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    // The server binds repeated keys only; a bracketed key would arrive as no ticks at all.
    return ok(options(ids(params, "violationTypeIds"), ids(params, "offenseLevelIds")));
  }),
  http.get(`${base}/dropdowns/departments`, () => ok(DEPARTMENTS)),
  http.get(`${base}/dropdowns/business-units`, ({ request }) => ok(TEAMS[Number(new URL(request.url).searchParams.get("departmentId"))] ?? [])),
  http.get(`${base}/dropdowns/employees`, ({ request }) => {
    const department = new URL(request.url).searchParams.get("departmentId");
    return ok<DropDownDto[]>(PEOPLE.filter((p) => p.id !== viewer() && (!department || p.departmentId === Number(department))).map((p) => ({ id: p.id, name: nameOf(p) })));
  }),
  http.get(`${base}/dropdowns/team-leads`, () => ok(TEAM_LEADS)),
  http.get(`${base}/employees/:employeeId/placement`, ({ params }) => {
    const found = person(Number(params.employeeId));
    if (!found) return fail(404, `Employee with id ${String(params.employeeId)} was not found.`);
    if (found.id === viewer()) return fail(409, "You cannot create a record about yourself.");
    return ok({ employeeId: found.id, positionTitle: found.position, departmentId: found.departmentId, departmentName: DEPARTMENTS.find((d) => d.id === found.departmentId)?.name });
  }),
  http.get(`${base}/:id/pdf`, ({ params }) => {
    const found = find(params.id);
    if (!found) return notFound(params.id);
    return new HttpResponse(PDF, { headers: { "Content-Type": "application/pdf", "Content-Disposition": `attachment; filename="OVR-${found.id}.pdf"` } });
  }),
  http.get(`${base}/:id`, ({ params }) => {
    const found = find(params.id);
    return found ? ok(detail(found)) : notFound(params.id);
  }),
  http.post(base, async ({ request }) => {
    if (isHr(request)) return forbidden();
    const body = (await request.json()) as CreateOvrRequest;
    if (!(body.employeeId > 0)) return invalid({ EmployeeId: [OVR_MESSAGES.employeeRequired] });
    if (body.employeeId === viewer()) return fail(409, "You cannot create a record about yourself.");
    const employee = person(body.employeeId);
    if (!employee) return notFound(body.employeeId);
    const { errors, ticks } = validate(body, body.employeeId, []);
    Object.assign(errors, body.supervisorSignature ? signatureErrors(body.supervisorSignature, "SupervisorSignature", OVR_MESSAGES.supervisorSignatureRequired) : {});
    if (Object.keys(errors).length > 0) return invalid(errors);
    const now = manilaNow();
    const created: StoredOvr = {
      ...ovr(nextId++, body.employeeId, viewer(), now.slice(0, 10), { supervisor: Boolean(body.supervisorSignature), employee: false }, ticks),
      teamLeads: body.teamLeadIds.map((id) => ({ employeeId: id, name: nameFor(id) })),
      discussionSummary: body.discussionSummary, violationSummary: body.violationSummary,
      supervisorCommentsCommitments: body.supervisorCommentsCommitments, additionalNotes: body.additionalNotes,
      createdAt: now, version: now,
      signatures: body.supervisorSignature ? [{ ...sig("Supervisor", viewer(), now), signature: body.supervisorSignature }] : [],
    };
    rows = [created, ...rows];
    return ok(detail(created), "Violation report has been successfully created.");
  }),
  http.put(`${base}/:id`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as UpdateOvrRequest;
    if (found.employeeId === viewer()) return fail(409, "You cannot edit a record about yourself.");
    if (found.isSignedByEmployee) return fail(409, "The employee has signed this record, so it can no longer be edited.");
    if (!detail(found).canEdit) return fail(409, "You can only edit records you created.");
    const { errors, ticks } = validate(body, found.employeeId, found.teamLeads.map((t) => t.employeeId));
    if (Object.keys(errors).length > 0) return invalid(errors);
    const edited = save({
      ...found, ...ticks, teamLeads: body.teamLeadIds.map((id) => ({ employeeId: id, name: nameFor(id) })),
      discussionSummary: body.discussionSummary, violationSummary: body.violationSummary,
      supervisorCommentsCommitments: body.supervisorCommentsCommitments, additionalNotes: body.additionalNotes, version: manilaNow(),
    });
    return ok(detail(edited), "Violation report has been successfully updated.");
  }),
  http.delete(`${base}/:id`, ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    if (found.employeeId === viewer()) return fail(409, "You cannot delete a record about yourself.");
    if (!detail(found).canDelete) return fail(409, "The employee has signed this record, so your access can no longer delete it.");
    rows = rows.filter((r) => r.id !== found.id);
    return ok(undefined, "Violation report has been successfully deleted.");
  }),
  http.post(`${base}/:id/acknowledge`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as AcknowledgeOvrRequest;
    const errors: Record<string, string[]> = signatureErrors(body.signature, "Signature", OVR_MESSAGES.employeeSignatureRequired);
    const comment = richTextProblem(body.employeeCommentsCommitments, OVR_RICH_LIMITS, EMPLOYEE_COMMENTS_FIELD.problems);
    if (comment) errors.EmployeeCommentsCommitments = [comment];
    if (!body.version) errors.Version = [RECORD_CHANGED_RELOAD];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (found.employeeId !== viewer()) return fail(409, "Only the employee this record is about can sign as the employee.");
    if (found.isSignedByEmployee) return fail(409, "This record has already been signed as Employee.");
    if (body.version !== found.version) return fail(409, RECORD_CHANGED);
    const now = manilaNow();
    save({
      ...found, employeeCommentsCommitments: body.employeeCommentsCommitments, isSignedByEmployee: true, version: now,
      signatures: [...found.signatures, { ...sig("Employee", viewer(), now), signature: body.signature }],
    });
    return ok(undefined, "Violation report acknowledged.");
  }),
  http.post(`${base}/:id/supervisor-sign`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as SupervisorSignOvrRequest;
    const errors = signatureErrors(body.signature, "Signature", OVR_MESSAGES.supervisorSignatureRequired);
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (found.employeeId === viewer()) return fail(409, "You cannot sign as the supervisor on a record about yourself.");
    if (found.status === "Completed") return fail(409, "This record is completed and can no longer be signed.");
    if (found.isSignedBySupervisor) return fail(409, "This record has already been signed as Supervisor.");
    if (!detail(found).canSupervisorSign) return fail(409, "You can only edit records you created.");
    const now = manilaNow();
    save({ ...found, isSignedBySupervisor: true, version: now, signatures: [{ ...sig("Supervisor", viewer(), now), signature: body.signature }, ...found.signatures] });
    return ok(undefined, "Violation report signed.");
  }),
];
