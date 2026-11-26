import { HttpResponse, http } from "msw";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import type {
  AcknowledgeScorecardRequest, CreateScorecardRequest, ScorecardDashboardSummaryDto, ScorecardDashboardSummaryRequest,
  ScorecardDetailDto, ScorecardListItemDto, ScorecardSummaryReportDto, ScorecardTableRequest,
} from "@features/scorecards/types";
import { isValidPeriod, SCORECARD_MESSAGES, supervisorCommentProblem } from "@features/scorecards/schema";
import { signatureProblem } from "@shared/coretrack/lib/signatureImage";
import { mockUser } from "./fixtures";

/**
 * Mirrors ScorecardsController for UI work: the DTO shapes, the envelope, 400 field keys, 404 for a
 * missing record, 409 for a refused action. Shape only: scope, the senior-staff overlay and the
 * real Summary Report are the server's, and the real contract is checked against the API.
 */
export const SFR3 = 19;
const ME = mockUser.referenceId;
export const DEPARTMENTS: DropDownDto[] = [{ id: SFR3, name: "Operations - SFR3 (American Ave)" }, { id: 7, name: "Operations - Customer Support" }];
export const TEAMS: Record<number, DropDownDto[]> = { [SFR3]: [{ id: 191, name: "Team Alpha" }, { id: 192, name: "Team Bravo" }], 7: [{ id: 71, name: "Team Delta" }] };

export interface Person { id: number; first: string; last: string; departmentId: number; teamId: number; position: string; email: boolean }
export const PEOPLE: Person[] = [
  { id: ME, first: "Template", last: "Developer", departmentId: SFR3, teamId: 191, position: "Team Lead", email: true },
  { id: 2001, first: "Juan", last: "Dela Cruz", departmentId: SFR3, teamId: 191, position: "Sales Agent", email: true },
  { id: 2002, first: "Ana", last: "Reyes", departmentId: SFR3, teamId: 192, position: "Sales Agent", email: false },
  { id: 2003, first: "Carlo", last: "Mendoza", departmentId: 7, teamId: 71, position: "Customer Service Representative", email: true },
];
export const nameOf = (p: Person) => `${p.first} ${p.last}`;
export const person = (id: number) => PEOPLE.find((p) => p.id === id);

export function manilaNow(): string {
  return new Date(Date.now() + 8 * 60 * 60 * 1000).toISOString().slice(0, 19);
}

/** The Summary Report the mocks give (the evaluation mocks reuse it); SFR3 cards for SFR3 people only. */
export function report(employeeId: number, start: string): ScorecardSummaryReportDto {
  const sfr3 = person(employeeId)?.departmentId === SFR3;
  const month = start.slice(0, 7);
  return {
    attendance: [
      { shiftDate: `${month}-03`, shiftStart: `${month}-03T08:00:00`, shiftEnd: `${month}-03T17:00:00`, attendanceRemarks: "ABSENT" },
      { shiftDate: `${month}-10`, shiftStart: `${month}-10T08:00:00`, shiftEnd: `${month}-10T17:00:00`, clockIn: `${month}-10T08:12:00`, attendanceRemarks: "LATE", late: "00:12:00" },
    ],
    absenceCount: 1,
    lateCount: 1,
    showSfr3Metrics: sfr3,
    sfr3Metrics: sfr3
      ? [
          { sourceRecordId: 1, periodStartDate: `${month}-02`, cadence: "Weekly", performanceScore: 3.2, notes: "Tier: Green · PPH: 1.42 Points: 31 Hours: 21.8" },
          { sourceRecordId: 2, periodStartDate: `${month}-09`, cadence: "Weekly", performanceScore: 2.1, notes: "Tier: Red · PPH: 0.88 Points: 18 Hours: 20.4" },
        ]
      : [],
    showSfr3Aggregates: sfr3,
    sfr3Aggregates: sfr3 ? [{ sourceRecordId: 9, periodStartDate: `${month}-01`, cadence: "Monthly", performanceScore: 2.8, color: "Yellow" }] : [],
  };
}

/**
 * BR-SCR-007 comments for the record pages: a rich one with a table and a screenshot (29, which its own
 * employee can acknowledge), legacy multi-line plain text (31) and a hostile row (28) that only a database
 * edit could produce; RichTextView must show it without the image or the javascript: link.
 */
const TINY_PNG = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAAKklEQVR42mNYLG9KEpImEdwkETCMOmjUQaMOGnXQqINGHTTqoFEH0ddBAM6X0y5MCo2lAAAAAElFTkSuQmCC";
const COMMENTS: Record<number, string> = {
  29: "<p>Good month overall. <strong>Attendance</strong> still needs work:</p>"
    + "<ul><li>Two late arrivals in week 2</li><li>One absence on the 3rd</li></ul>"
    + "<table><thead><tr><th>Week</th><th>Shift date</th><th>Clock in</th><th>Clock out</th><th>Late</th><th>Absent</th><th>PPH</th><th>Remarks</th></tr></thead>"
    + "<tbody><tr><td>1</td><td>2026-10-03</td><td>—</td><td>—</td><td>0</td><td>1</td><td>0.00</td><td>Absent, no call</td></tr>"
    + "<tr><td>2</td><td>2026-10-10</td><td>08:12</td><td>17:00</td><td>1</td><td>0</td><td>1.42</td><td>Traffic</td></tr>"
    + "<tr><td>3</td><td>2026-10-17</td><td>07:55</td><td>17:02</td><td>0</td><td>0</td><td>1.51</td><td>On time</td></tr></tbody></table>"
    + "<p>Dashboard snapshot:</p><p><img src=\"" + TINY_PNG + "\"></p><p>See the <a href=\"https://example.com/attendance\">attendance policy</a>.</p>",
  31: "Two absences this period.\nLet us work on attendance.\n\n- Arrive by 8:00\n- Call in before 7:30 when sick",
  28: "<p>Hostile check: <img src=x onerror=alert(1)> and <a href=\"javascript:alert(1)\">a scripted link</a>.</p>",
};

function record(id: number, employeeId: number, evaluatorId: number, start: string, end: string, signedByEmployee: boolean): ScorecardDetailDto {
  const employee = person(employeeId)!;
  const evaluator = person(evaluatorId);
  return {
    id, employeeId, employeeFirstName: employee.first, employeeLastName: employee.last, employeeName: nameOf(employee),
    employeePosition: employee.position, departmentId: employee.departmentId,
    departmentName: DEPARTMENTS.find((d) => d.id === employee.departmentId)?.name,
    businessUnit: TEAMS[employee.departmentId]?.find((t) => t.id === employee.teamId)?.name,
    evaluatorId, evaluatorName: evaluator ? nameOf(evaluator) : "Maria Santos",
    evaluationDate: end, periodStartDate: start, periodEndDate: end,
    supervisorComments: COMMENTS[id] ?? "Two absences this period; let us work on attendance.",
    agentComments: signedByEmployee ? "I will arrive on time." : undefined,
    status: signedByEmployee ? "Completed" : "Pending",
    isSignedByEmployee: signedByEmployee,
    snapshotAt: `${end}T09:00:00`, createdAt: `${end}T09:00:00`, createdBy: evaluatorId, version: `${end}T09:00:00`,
    signatures: [],
    summaryReport: report(employeeId, start),
  };
}

let rows: ScorecardDetailDto[] = [
  record(31, 2001, ME, "2026-10-01", "2026-10-31", false),
  record(30, 2003, ME, "2026-10-01", "2026-10-31", true),
  record(29, ME, 3001, "2026-10-01", "2026-10-31", false),
  record(28, 2002, 3001, "2026-09-01", "2026-09-30", true),
];
let nextId = 32;

/** SEC M4: the server's RecordVersion messages (an acknowledgement of a record edited since it was opened). */
export const RECORD_CHANGED = "This record changed after you opened it. Reload and review it before signing.";
export const RECORD_CHANGED_RELOAD = "Reload the record and review it before signing.";

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) =>
  HttpResponse.json({ isSuccess: false, message, errors }, { status });
const notFound = (id: unknown) => fail(404, `Scorecard with id ${String(id)} was not found.`);
const invalid = (errors: Record<string, string[]>) => fail(400, "One or more validation errors occurred.", errors);

function listItem(r: ScorecardDetailDto): ScorecardListItemDto {
  return {
    id: r.id, employeeId: r.employeeId, employeeName: r.employeeName, evaluatorId: r.evaluatorId, evaluatorName: r.evaluatorName,
    departmentName: r.departmentName, evaluationDate: r.evaluationDate, periodStartDate: r.periodStartDate,
    periodEndDate: r.periodEndDate, status: r.status, createdAt: r.createdAt,
  };
}

const SORT: Record<string, keyof ScorecardListItemDto> = {
  EvaluationDate: "evaluationDate", PeriodStartDate: "periodStartDate", PeriodEndDate: "periodEndDate", EmployeeName: "employeeName",
  EvaluatorName: "evaluatorName", DepartmentName: "departmentName", Status: "status", CreatedAt: "createdAt",
};

/** The table's and the tiles' rows: the two dashboard filters (the server shares one query the same way). */
function dashboardRows(filters: ScorecardDashboardSummaryRequest): ScorecardDetailDto[] {
  return rows.filter((r) => {
    const p = person(r.employeeId);
    return (!filters.departmentId || p?.departmentId === filters.departmentId)
      && (!filters.businessUnitId || p?.teamId === filters.businessUnitId);
  });
}

function dashboardSummary(filters: ScorecardDashboardSummaryRequest): ScorecardDashboardSummaryDto {
  const list = dashboardRows(filters);
  const sfr3 = list.filter((r) => r.summaryReport.showSfr3Metrics || r.summaryReport.showSfr3Aggregates);
  return {
    records: list.length,
    completed: list.filter((r) => r.status === "Completed").length,
    pending: list.filter((r) => r.status === "Pending").length,
    sfr3Employees: new Set(sfr3.map((r) => r.employeeId)).size,
  };
}

function table(body: ScorecardTableRequest): DataTableResponse<ScorecardListItemDto> {
  const scoped = dashboardRows(body).map(listItem);
  const needle = body.search?.toLowerCase();
  const filtered = needle
    ? scoped.filter((r) => [r.employeeName, r.evaluatorName, r.departmentName, r.status].some((t) => t?.toLowerCase().includes(needle)))
    : scoped;
  const key = SORT[body.sortColumn ?? ""] ?? "evaluationDate";
  const sorted = [...filtered].sort((a, b) => String(a[key] ?? "").localeCompare(String(b[key] ?? "")) * (body.sortDirection === "desc" ? -1 : 1));
  const length = body.length > 0 ? Math.min(body.length, 500) : 10;
  return { draw: body.draw, recordsTotal: scoped.length, recordsFiltered: filtered.length, data: sorted.slice(body.start, body.start + length) };
}

/** A one-page PDF, enough for the browser to open the download. */
export const PDF = "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj 2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj 3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF";

export const scorecardHandlers = [
  http.post("/api/scorecards/table", async ({ request }) => ok(table((await request.json()) as ScorecardTableRequest))),
  http.get("/api/scorecards/dashboard-summary", ({ request }) => {
    const params = new URL(request.url).searchParams;
    const id = (name: string) => (params.get(name) ? Number(params.get(name)) : undefined);
    return ok(dashboardSummary({ departmentId: id("departmentId"), businessUnitId: id("businessUnitId") }));
  }),
  http.get("/api/scorecards/mine", () => ok(rows.filter((r) => r.employeeId === ME).map(listItem))),
  http.get("/api/scorecards/dropdowns/departments", () => ok(DEPARTMENTS)),
  http.get("/api/scorecards/dropdowns/business-units", ({ request }) =>
    ok(TEAMS[Number(new URL(request.url).searchParams.get("departmentId"))] ?? [])),
  http.get("/api/scorecards/dropdowns/employees", ({ request }) => {
    const params = new URL(request.url).searchParams;
    const department = Number(params.get("departmentId"));
    const team = params.get("businessUnitId") ? Number(params.get("businessUnitId")) : null;
    return ok(PEOPLE.filter((p) => p.id !== ME && p.departmentId === department && (team === null || p.teamId === team))
      .map((p) => ({ id: p.id, name: nameOf(p) })));
  }),
  http.get("/api/scorecards/summary-report", ({ request }) => {
    const params = new URL(request.url).searchParams;
    const employeeId = Number(params.get("employeeId"));
    const start = params.get("periodStartDate");
    if (!isValidPeriod(start, params.get("periodEndDate"))) return invalid({ PeriodStartDate: [SCORECARD_MESSAGES.periodRequired] });
    if (employeeId === ME) return fail(409, "You cannot create a record about yourself.");
    return person(employeeId) ? ok(report(employeeId, start!)) : fail(404, `Employee with id ${employeeId} was not found.`);
  }),
  http.get("/api/scorecards/:id/pdf", ({ params }) => {
    const found = rows.find((r) => r.id === Number(params.id));
    if (!found) return notFound(params.id);
    return new HttpResponse(PDF, {
      headers: { "Content-Type": "application/pdf", "Content-Disposition": `attachment; filename="${found.employeeLastName} ${found.employeeFirstName} - Scorecard.pdf"` },
    });
  }),
  http.get("/api/scorecards/:id", ({ params }) => {
    const found = rows.find((r) => r.id === Number(params.id));
    return found ? ok(found) : notFound(params.id);
  }),
  http.post("/api/scorecards", async ({ request }) => {
    const body = (await request.json()) as CreateScorecardRequest;
    const errors: Record<string, string[]> = {};
    if (!(body.departmentId > 0)) errors.DepartmentId = [SCORECARD_MESSAGES.departmentRequired];
    if (!(body.employeeId > 0)) errors.EmployeeId = [SCORECARD_MESSAGES.employeeRequired];
    if (!body.evaluationDate) errors.EvaluationDate = [SCORECARD_MESSAGES.evaluationDateRequired];
    if (!isValidPeriod(body.periodStartDate, body.periodEndDate)) errors.PeriodStartDate = [SCORECARD_MESSAGES.periodRequired];
    const comments = supervisorCommentProblem(body.supervisorComments); // the editor sends rich HTML
    if (comments) errors.SupervisorComments = [comments];
    const sig = body.supervisorSignature ? signatureProblem(body.supervisorSignature) : SCORECARD_MESSAGES.supervisorSignatureRequired;
    if (sig) errors.SupervisorSignature = [sig];
    if (Object.keys(errors).length > 0) return invalid(errors);
    const created = record(nextId++, body.employeeId, ME, body.periodStartDate!, body.periodEndDate!, false);
    created.evaluationDate = body.evaluationDate!;
    created.supervisorComments = body.supervisorComments;
    created.createdAt = created.snapshotAt = created.version = manilaNow();
    created.signatures = [{ role: "supervisor", signedByEmployeeId: ME, signerName: nameOf(person(ME)!), signature: body.supervisorSignature!, signedAt: manilaNow() }];
    rows = [created, ...rows];
    return ok(created, "Scorecard submitted successfully!");
  }),
  http.delete("/api/scorecards/:id", ({ params }) => {
    if (!rows.some((r) => r.id === Number(params.id))) return notFound(params.id);
    rows = rows.filter((r) => r.id !== Number(params.id));
    return ok(undefined, "Scorecard has been successfully deleted.");
  }),
  http.post("/api/scorecards/:id/acknowledge", async ({ params, request }) => {
    const found = rows.find((r) => r.id === Number(params.id));
    if (!found) return notFound(params.id);
    const body = (await request.json()) as AcknowledgeScorecardRequest;
    const errors: Record<string, string[]> = {};
    if (!body.agentComments?.trim()) errors.AgentComments = [SCORECARD_MESSAGES.agentCommentsRequired];
    const sig = body.signature ? signatureProblem(body.signature) : SCORECARD_MESSAGES.employeeSignatureRequired;
    if (sig) errors.Signature = [sig];
    if (!body.version) errors.Version = [RECORD_CHANGED_RELOAD];
    if (Object.keys(errors).length > 0) return invalid(errors);
    if (found.employeeId !== ME) return fail(409, "Only the employee this scorecard is about can acknowledge it.");
    if (found.isSignedByEmployee) return fail(409, "This record is completed and can no longer be signed.");
    if (body.version !== found.version) return fail(409, RECORD_CHANGED); // SEC M4
    const signed = {
      ...found, status: "Completed", isSignedByEmployee: true, agentComments: body.agentComments,
      signatures: [...found.signatures, { role: "employee", signedByEmployeeId: ME, signerName: found.employeeName, signature: body.signature!, signedAt: manilaNow() }],
    };
    rows = rows.map((r) => (r.id === found.id ? signed : r));
    return ok(undefined, "Scorecard acknowledged.");
  }),
  http.post("/api/scorecards/:id/email", ({ params }) => {
    const found = rows.find((r) => r.id === Number(params.id));
    if (!found) return notFound(params.id);
    if (found.status === "Completed") return ok(undefined, "The signed scorecard was emailed.");
    if (!person(found.employeeId)?.email) {
      return fail(409, `Cannot send scorecard acknowledgement: employee (ID ${found.employeeId}) has no company email on record.`);
    }
    return ok(undefined, "Scorecard sent to the employee for acknowledgement.");
  }),
];
