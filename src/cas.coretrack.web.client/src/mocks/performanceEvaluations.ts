import { HttpResponse, http } from "msw";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { PREVIEW_HEADER } from "@shared/coretrack/lib/preview";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { overallScore, ratingBand } from "@shared/coretrack/lib/scoring";
import { signatureProblem } from "@shared/coretrack/lib/signatureImage";
import { SCORECARD_MESSAGES, isValidPeriod } from "@features/scorecards/schema";
import { ACTION_PLAN_FIELDS, ACTION_PLAN_LIMITS } from "@features/performanceEvaluations/lib/actionPlan";
import { EVALUATION_MESSAGES, scoreProblem } from "@features/performanceEvaluations/schema";
import type {
  AcknowledgeEvaluationRequest, CreateEvaluationRequest, EvaluationDashboardSummaryDto, EvaluationDetailDto,
  EvaluationListItemDto, EvaluationRatingBandDto, EvaluationScoreRequest, EvaluationTableRequest, EvaluationTemplateDto,
  UpdateEvaluationRequest,
} from "@features/performanceEvaluations/types";
import { MOCK_ROLE, mockUser } from "./fixtures";
import {
  DEPARTMENTS, PDF, PEOPLE, RECORD_CHANGED, RECORD_CHANGED_RELOAD, SFR3, TEAMS, manilaNow, nameOf, person, report,
} from "./scorecards";

/**
 * Mirrors PerformanceEvaluationsController for UI work: the DTO shapes, the envelope, 400 field keys, 404
 * for a missing record, 409 for a refused action, and HR view-only (BR-PEV-011): an HR caller (the `hr`
 * mock role, or the Admin's "Preview as HR") sees SFR3 evaluations only, a non-SFR3 id is 404 (#40), and
 * every write is refused (403 for the HR-only role; the preview's 409 comes from the catch-all handler).
 * Shape only: real scope, scoring and the Summary Report are the server's; the contract is checked
 * against the API.
 */
const ME = mockUser.referenceId;
const base = "/api/performance-evaluations";
const TINY_PNG = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAAKklEQVR42mNYLG9KEpImEdwkETCMOmjUQaMOGnXQqINGHTTqoFEH0ddBAM6X0y5MCo2lAAAAAElFTkSuQmCC";

/** The default form (TemplateId 1; BR-PEV-009): the deck's three sections and weights, sample criteria. */
const TEMPLATE: Omit<EvaluationTemplateDto, "departmentId" | "isDefault"> = {
  templateId: 1,
  templateName: "Standard Performance Evaluation",
  sections: [
    {
      sectionId: 1, title: "Skills and Knowledge", percentage: 30, description: "Knowledge of the job and the skills it needs.",
      criteria: [
        { criterionId: 101, criterionName: "Product and Process Knowledge" },
        { criterionId: 102, criterionName: "Communication Skills" },
        { criterionId: 103, criterionName: "Problem Solving" },
      ],
    },
    {
      sectionId: 2, title: "Quantity and Quality of Work", percentage: 35,
      criteria: [
        { criterionId: 201, criterionName: "Productivity" },
        { criterionId: 202, criterionName: "Accuracy" },
        { criterionId: 203, criterionName: "Meeting Targets" },
      ],
    },
    {
      sectionId: 3, title: "Approach to Work", percentage: 35,
      criteria: [
        { criterionId: 301, criterionName: "Attendance and Punctuality" },
        { criterionId: 302, criterionName: "Teamwork", description: "Works well with the team and the supervisor." },
        { criterionId: 303, criterionName: "Initiative" },
        { criterionId: 304, criterionName: "Adaptability" },
      ],
    },
  ],
  // The old rows' upper-case labels; stored maxima leave gaps (display only, BR-PEV-004).
  ratingBands: [
    { ratingId: 1, label: "OUTSTANDING", minScore: 4.9, maxScore: 5 },
    { ratingId: 2, label: "EXCEEDS EXPECTATIONS", minScore: 4, maxScore: 4.89 },
    { ratingId: 3, label: "MEETS EXPECTATIONS", minScore: 3, maxScore: 3.99 },
    { ratingId: 4, label: "NEEDS IMPROVEMENT/ MARGINAL", minScore: 2, maxScore: 2.99 },
    { ratingId: 5, label: "UNSATISFACTORY", minScore: 0, maxScore: 1.99 },
  ],
};
const CRITERIA = TEMPLATE.sections.flatMap((s) => s.criteria.map((c) => ({ ...c, section: s })));

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) =>
  HttpResponse.json({ isSuccess: false, message, errors }, { status });
const notFound = (id: unknown) => fail(404, `Performance evaluation with id ${String(id)} was not found.`);
const invalid = (errors: Record<string, string[]>) => fail(400, "One or more validation errors occurred.", errors);
const forbidden = () => fail(403, "You do not have permission to perform this action.");

/** The HR-only role, or an Admin previewing HR (the preview's writes never get here: the catch-all answers 409). */
function isHr(request: Request): boolean {
  return MOCK_ROLE === "hr" || (mockUser.canPreview && request.headers.get(PREVIEW_HEADER) === "HR_PERSONNEL");
}

/** Scores and saved weights → sections, overall and the band (the client's mirror of EvaluationScoring). */
function scored(scores: Record<number, { score: number; comment?: string | null }>, bands: readonly EvaluationRatingBandDto[]) {
  const sections = TEMPLATE.sections.map((s) => {
    const items = s.criteria.map((c) => ({
      criterionId: c.criterionId, criterionName: c.criterionName, description: c.description,
      score: scores[c.criterionId]?.score ?? 0, comment: scores[c.criterionId]?.comment ?? null,
    }));
    const rating = (items.reduce((sum, i) => sum + i.score, 0) / items.length) * s.percentage / 100;
    return { sectionId: s.sectionId, title: s.title, description: s.description, percentage: s.percentage, rating, items };
  });
  const overall = overallScore(sections.map((s) => ({ percentage: s.percentage, scores: s.items.map((i) => i.score) })));
  return { sections, overall, band: ratingBand(overall, bands) };
}

function evaluation(
  id: number, employeeId: number, evaluatorId: number, start: string, end: string, signed: boolean, all: number[],
): EvaluationDetailDto {
  const employee = person(employeeId)!;
  const evaluator = person(evaluatorId);
  const scores = Object.fromEntries(CRITERIA.map((c, i) => [c.criterionId, { score: all[i] ?? all[all.length - 1], comment: i === 0 ? "Knows the product well." : null }]));
  const result = scored(scores, TEMPLATE.ratingBands);
  const evaluatorName = evaluator ? nameOf(evaluator) : "Maria Santos";
  return {
    id, templateId: TEMPLATE.templateId, templateName: TEMPLATE.templateName,
    employeeId, employeeFirstName: employee.first, employeeLastName: employee.last, employeeName: nameOf(employee),
    employeePosition: employee.position, departmentId: employee.departmentId,
    departmentName: DEPARTMENTS.find((d) => d.id === employee.departmentId)?.name,
    businessUnit: TEAMS[employee.departmentId]?.find((t) => t.id === employee.teamId)?.name,
    evaluatorId, evaluatorName,
    evaluationDate: end, periodStartDate: start, periodEndDate: end,
    overallScore: result.overall, ratingId: result.band?.ratingId, ratingLabel: result.band?.label,
    sections: result.sections, ratingBands: TEMPLATE.ratingBands,
    strengths: "<p>Calm and clear on difficult calls.</p><ul><li>Strong product knowledge</li><li>Helps new hires</li></ul>",
    areasForImprovement: "<p>Arrive on time for every shift.</p>",
    additionalRemarks: id % 2 === 0 ? "Keep it up." : null,
    status: signed ? "Completed" : "Pending",
    isSignedByEmployee: signed,
    snapshotAt: `${end}T09:00:00`, createdAt: `${end}T09:00:00`, createdBy: evaluatorId, version: `${end}T09:00:00`,
    signatures: [
      { role: "supervisor", signedByEmployeeId: evaluatorId, signerName: evaluatorName, signature: TINY_PNG, signedAt: `${end}T09:00:00` },
      ...(signed ? [{ role: "employee", signedByEmployeeId: employeeId, signerName: nameOf(employee), signature: TINY_PNG, signedAt: `${end}T15:30:00` }] : []),
    ],
    summaryReport: report(employeeId, start),
  };
}

// 41: editable by the fixture Admin; 40: non-SFR3 (HR gets 404); 39: about the fixture user (My records,
// Acknowledge); 38: exactly 4.000, the Exceeds boundary (BR-PEV-003/004); 37: Outstanding.
let rows: EvaluationDetailDto[] = [
  evaluation(41, 2001, ME, "2026-10-01", "2026-10-31", false, [4, 3.5, 4, 3, 4, 3.75, 4, 3, 3.5, 4]),
  evaluation(40, 2003, ME, "2026-10-01", "2026-10-31", true, [3, 3, 3, 3, 3, 3, 3, 3, 3, 3]),
  evaluation(39, ME, 3001, "2026-10-01", "2026-10-31", false, [4, 4, 4, 4, 4, 4, 4, 3, 4, 4]),
  evaluation(38, 2002, 3001, "2026-09-01", "2026-09-30", true, [4]),
  evaluation(37, 2001, 3001, "2026-07-01", "2026-09-30", true, [5]),
  // BR-PEV-008: the saved label wins over the template's CURRENT bands. 36: a migrated band id that is not
  // among them; 35: band 3 renamed since it was saved.
  { ...evaluation(36, 2002, 3001, "2026-04-01", "2026-06-30", true, [3.5]), ratingId: 90, ratingLabel: "SATISFACTORY (2025 SCALE)" },
  { ...evaluation(35, 2001, 3001, "2026-04-01", "2026-06-30", true, [3.5]), ratingLabel: "MEETS (OLD WORDING)" },
];
let nextId = 42;

/** HR sees the evaluations whose STORED department is SFR3 (BR-PEV-011); everyone else, every row (mock). */
const visible = (request: Request) => (isHr(request) ? rows.filter((r) => r.departmentId === SFR3) : rows);
const find = (request: Request, id: unknown) => visible(request).find((r) => r.id === Number(id));

function listItem(r: EvaluationDetailDto): EvaluationListItemDto {
  return {
    id: r.id, employeeId: r.employeeId, employeeName: r.employeeName, evaluatorId: r.evaluatorId, evaluatorName: r.evaluatorName,
    departmentName: r.departmentName, evaluationDate: r.evaluationDate, periodStartDate: r.periodStartDate,
    periodEndDate: r.periodEndDate, overallScore: r.overallScore, ratingLabel: r.ratingLabel, status: r.status, createdAt: r.createdAt,
  };
}

const SORT: Record<string, keyof EvaluationListItemDto> = {
  EvaluationDate: "evaluationDate", PeriodStartDate: "periodStartDate", PeriodEndDate: "periodEndDate", EmployeeName: "employeeName",
  EvaluatorName: "evaluatorName", DepartmentName: "departmentName", OverallScore: "overallScore", RatingLabel: "ratingLabel",
  Status: "status", CreatedAt: "createdAt",
};

function dashboardRows(request: Request, departmentId?: number, businessUnitId?: number): EvaluationDetailDto[] {
  return visible(request).filter((r) => {
    const p = person(r.employeeId);
    return (!departmentId || p?.departmentId === departmentId) && (!businessUnitId || p?.teamId === businessUnitId);
  });
}

function table(request: Request, body: EvaluationTableRequest): DataTableResponse<EvaluationListItemDto> {
  const scoped = dashboardRows(request, body.departmentId, body.businessUnitId).map(listItem);
  const needle = body.search?.toLowerCase();
  const filtered = needle
    ? scoped.filter((r) => [r.employeeName, r.evaluatorName, r.departmentName, r.ratingLabel, r.status].some((t) => t?.toLowerCase().includes(needle)))
    : scoped;
  const key = SORT[body.sortColumn ?? ""] ?? "evaluationDate";
  const compare = (a: EvaluationListItemDto, b: EvaluationListItemDto) =>
    key === "overallScore" ? (a.overallScore ?? 0) - (b.overallScore ?? 0) : String(a[key] ?? "").localeCompare(String(b[key] ?? ""));
  const sorted = [...filtered].sort((a, b) => compare(a, b) * (body.sortDirection === "desc" ? -1 : 1));
  const length = body.length > 0 ? Math.min(body.length, 500) : 10;
  return { draw: body.draw, recordsTotal: scoped.length, recordsFiltered: filtered.length, data: sorted.slice(body.start, body.start + length) };
}

/** EvaluationValidators + the service's "every criterion once" check, as 400 field errors. */
function validate(body: Partial<CreateEvaluationRequest>, criterionIds: readonly number[], create: boolean): Record<string, string[]> {
  const errors: Record<string, string[]> = {};
  if (create && !((body.departmentId ?? 0) > 0)) errors.DepartmentId = [SCORECARD_MESSAGES.departmentRequired];
  if (create && !((body.employeeId ?? 0) > 0)) errors.EmployeeId = [SCORECARD_MESSAGES.employeeRequired];
  if (!body.evaluationDate) errors.EvaluationDate = [SCORECARD_MESSAGES.evaluationDateRequired];
  if (!isValidPeriod(body.periodStartDate, body.periodEndDate)) errors.PeriodStartDate = [SCORECARD_MESSAGES.periodRequired];
  const responses: EvaluationScoreRequest[] = body.responses ?? [];
  const posted = responses.map((r) => r.criterionId);
  if (responses.some((r) => r.score === null || r.score === undefined) || responses.length === 0) {
    errors.Responses = [EVALUATION_MESSAGES.scoresRequired];
  } else if (responses.some((r) => scoreProblem(String(r.score)) !== null)) {
    errors.Responses = [EVALUATION_MESSAGES.scoreOutOfRange];
  } else if (posted.length !== criterionIds.length || !criterionIds.every((id) => posted.includes(id))) {
    errors.Responses = [EVALUATION_MESSAGES.scoresDoNotMatchForm];
  }
  for (const field of ACTION_PLAN_FIELDS) {
    const key = field.name.charAt(0).toUpperCase() + field.name.slice(1);
    const problem = richTextProblem(body[field.name], ACTION_PLAN_LIMITS, field.problems);
    if (problem) errors[key] = [problem];
  }
  if (create) {
    const sig = body.supervisorSignature ? signatureProblem(body.supervisorSignature) : SCORECARD_MESSAGES.supervisorSignatureRequired;
    if (sig) errors.SupervisorSignature = [sig];
  }
  return errors;
}

const scoreMap = (responses: readonly EvaluationScoreRequest[]) =>
  Object.fromEntries(responses.map((r) => [r.criterionId, { score: Number(r.score), comment: r.comment }]));

export const evaluationHandlers = [
  http.post(`${base}/table`, async ({ request }) => ok(table(request, (await request.json()) as EvaluationTableRequest))),
  http.get(`${base}/dashboard-summary`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const id = (name: string) => (params.get(name) ? Number(params.get(name)) : undefined);
    const list = dashboardRows(request, id("departmentId"), id("businessUnitId"));
    const sfr3 = list.filter((r) => r.summaryReport.showSfr3Metrics || r.summaryReport.showSfr3Aggregates);
    const summary: EvaluationDashboardSummaryDto = {
      records: list.length,
      completed: list.filter((r) => r.status === "Completed").length,
      pending: list.filter((r) => r.status === "Pending").length,
      sfr3Employees: new Set(sfr3.map((r) => r.employeeId)).size,
    };
    return ok(summary);
  }),
  http.get(`${base}/mine`, () => ok(rows.filter((r) => r.employeeId === ME).map(listItem))),
  http.get(`${base}/dropdowns/departments`, ({ request }) =>
    ok(isHr(request) ? DEPARTMENTS.filter((d) => d.id === SFR3) : DEPARTMENTS)),
  http.get(`${base}/dropdowns/business-units`, ({ request }) =>
    ok(TEAMS[Number(new URL(request.url).searchParams.get("departmentId"))] ?? [])),
  http.get(`${base}/dropdowns/employees`, ({ request }) => {
    if (isHr(request)) return ok<DropDownDto[]>([]); // EmployeeRecord scope: HR reaches no subject
    const params = new URL(request.url).searchParams;
    const department = Number(params.get("departmentId"));
    const team = params.get("businessUnitId") ? Number(params.get("businessUnitId")) : null;
    return ok(PEOPLE.filter((p) => p.id !== ME && p.departmentId === department && (team === null || p.teamId === team))
      .map((p) => ({ id: p.id, name: nameOf(p) })));
  }),
  http.get(`${base}/template`, ({ request }) => {
    const employeeId = Number(new URL(request.url).searchParams.get("employeeId"));
    if (isHr(request)) return fail(409, "Your access is view-only.");
    if (employeeId === ME) return fail(409, "You cannot create a record about yourself.");
    const p = person(employeeId);
    if (!p) return fail(404, `Employee with id ${employeeId} was not found.`);
    const template: EvaluationTemplateDto = { ...TEMPLATE, isDefault: true, departmentId: p.departmentId };
    return ok(template);
  }),
  http.get(`${base}/summary-report`, ({ request }) => {
    const params = new URL(request.url).searchParams;
    const employeeId = Number(params.get("employeeId"));
    const start = params.get("periodStartDate");
    if (isHr(request)) return forbidden();
    if (!isValidPeriod(start, params.get("periodEndDate"))) return invalid({ PeriodStartDate: [SCORECARD_MESSAGES.periodRequired] });
    if (employeeId === ME) return fail(409, "You cannot create a record about yourself.");
    return person(employeeId) ? ok(report(employeeId, start!)) : fail(404, `Employee with id ${employeeId} was not found.`);
  }),
  http.get(`${base}/:id/pdf`, ({ request, params }) => {
    const found = find(request, params.id);
    if (!found) return notFound(params.id);
    return new HttpResponse(PDF, {
      headers: {
        "Content-Type": "application/pdf",
        "Content-Disposition": `attachment; filename="${found.employeeLastName} ${found.employeeFirstName} - Performance Evaluation.pdf"`,
      },
    });
  }),
  http.get(`${base}/:id`, ({ request, params }) => {
    const found = find(request, params.id);
    return found ? ok(found) : notFound(params.id);
  }),
  http.post(base, async ({ request }) => {
    if (isHr(request)) return forbidden();
    const body = (await request.json()) as CreateEvaluationRequest;
    const errors = validate(body, CRITERIA.map((c) => c.criterionId), true);
    if (Object.keys(errors).length > 0) return invalid(errors);
    const created = evaluation(nextId++, body.employeeId, ME, body.periodStartDate!, body.periodEndDate!, false, [0]);
    const result = scored(scoreMap(body.responses), TEMPLATE.ratingBands);
    Object.assign(created, {
      evaluationDate: body.evaluationDate!, sections: result.sections, overallScore: result.overall,
      ratingId: result.band?.ratingId, ratingLabel: result.band?.label,
      strengths: body.strengths, areasForImprovement: body.areasForImprovement, additionalRemarks: body.additionalRemarks,
      createdAt: manilaNow(), snapshotAt: manilaNow(), version: manilaNow(),
      signatures: [{ role: "supervisor", signedByEmployeeId: ME, signerName: nameOf(person(ME)!), signature: body.supervisorSignature!, signedAt: manilaNow() }],
    });
    rows = [created, ...rows];
    return ok(created, "Performance evaluation submitted successfully!");
  }),
  http.put(`${base}/:id`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(request, params.id);
    if (!found) return notFound(params.id);
    if (found.isSignedByEmployee) return fail(409, "This record has been signed by the employee and can no longer be edited.");
    const body = (await request.json()) as UpdateEvaluationRequest;
    const errors = validate(body, found.sections.flatMap((s) => s.items.map((i) => i.criterionId)), false);
    if (Object.keys(errors).length > 0) return invalid(errors);
    const result = scored(scoreMap(body.responses), found.ratingBands);
    // BR-PEV-008: an unchanged overall keeps its saved band.
    const band = result.overall === found.overallScore ? { ratingId: found.ratingId, label: found.ratingLabel } : result.band;
    const updated: EvaluationDetailDto = {
      ...found, sections: result.sections, overallScore: result.overall, ratingId: band?.ratingId, ratingLabel: band?.label,
      strengths: body.strengths, areasForImprovement: body.areasForImprovement, additionalRemarks: body.additionalRemarks, snapshotAt: manilaNow(),
      version: manilaNow(), // SEC M4: every edit moves the version
    };
    rows = rows.map((r) => (r.id === found.id ? updated : r));
    return ok(updated, "Performance evaluation updated successfully.");
  }),
  http.delete(`${base}/:id`, ({ request, params }) => {
    if (isHr(request)) return forbidden();
    if (!find(request, params.id)) return notFound(params.id);
    rows = rows.filter((r) => r.id !== Number(params.id));
    return ok(undefined, "Performance evaluation has been successfully deleted.");
  }),
  http.post(`${base}/:id/acknowledge`, async ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(request, params.id);
    if (!found) return notFound(params.id);
    const body = (await request.json()) as AcknowledgeEvaluationRequest;
    const sig = body.signature ? signatureProblem(body.signature) : SCORECARD_MESSAGES.employeeSignatureRequired;
    if (sig) return invalid({ Signature: [sig] });
    if (!body.version) return invalid({ Version: [RECORD_CHANGED_RELOAD] });
    if (found.employeeId !== ME) return fail(409, "Only the employee this evaluation is about can acknowledge it.");
    if (found.isSignedByEmployee) return fail(409, "This record is completed and can no longer be signed.");
    if (body.version !== found.version) return fail(409, RECORD_CHANGED); // SEC M4
    const signed: EvaluationDetailDto = {
      ...found, status: "Completed", isSignedByEmployee: true,
      signatures: [...found.signatures, { role: "employee", signedByEmployeeId: ME, signerName: found.employeeName, signature: body.signature!, signedAt: manilaNow() }],
    };
    rows = rows.map((r) => (r.id === found.id ? signed : r));
    return ok(undefined, "Performance evaluation acknowledged.");
  }),
  http.post(`${base}/:id/email`, ({ request, params }) => {
    if (isHr(request)) return forbidden();
    const found = find(request, params.id);
    if (!found) return notFound(params.id);
    if (found.status === "Completed") return ok(undefined, "The signed performance evaluation was emailed.");
    if (!person(found.employeeId)?.email) {
      return fail(409, `Cannot send the evaluation: employee (ID ${found.employeeId}) has no company email on record.`);
    }
    return ok(undefined, "Performance evaluation sent to the employee for acknowledgement.");
  }),
];
