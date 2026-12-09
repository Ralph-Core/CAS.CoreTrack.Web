import * as yup from "yup";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { SCORECARD_MESSAGES, isValidPeriod } from "@features/scorecards/schema";
import { ACTION_PLAN_FIELDS, ACTION_PLAN_LIMITS, type ActionPlanFieldName } from "@features/performanceEvaluations/lib/actionPlan";

/**
 * Mirror `EvaluationValidators.cs` (`EvaluationMessages`). The header, period and signature rules and
 * wording are Scorecard's (the server reuses `ScorecardRules`). The server validates every request again;
 * this is for immediate feedback only. Field names match the request DTOs, so `applyServerErrors` maps
 * the server's 400 keys (`Responses`, `Strengths`, …) onto them.
 */
export const EVALUATION_MESSAGES = {
  scoresRequired: "Score every criterion from 0 to 5.",
  scoreOutOfRange: "Each score must be from 0 to 5, with at most 2 decimals.",
  scoresDuplicated: "Each criterion can be scored only once.",
  scoresDoNotMatchForm: "The scores do not match this evaluation's form. Reload the page and score every criterion.",
  commentTooLong: "Each note must be 4,000 characters or fewer.",
} as const;

/** `ScorecardRules.MaxCommentLength`: one criterion's note. */
export const NOTE_MAX_LENGTH = 4000;

/**
 * BR-PEV-001: a score is 0 to 5 with at most 2 decimals (pev.Responses.Score is decimal(4,2)); a blank
 * is missing (the old form posted blanks as 0; the server now refuses them). Null when it is fine.
 *
 * @example
 * scoreProblem("4.5")  // → null
 * scoreProblem("")     // → "Score every criterion from 0 to 5."
 * scoreProblem("5.01") // → "Each score must be from 0 to 5, with at most 2 decimals."
 * scoreProblem("3.333")// → "Each score must be from 0 to 5, with at most 2 decimals."
 */
export function scoreProblem(value: string | null | undefined): string | null {
  const text = (value ?? "").trim();
  if (text === "") return EVALUATION_MESSAGES.scoresRequired;
  if (!/^\d+(\.\d{1,2})?$/.test(text) || Number(text) > 5) return EVALUATION_MESSAGES.scoreOutOfRange;
  return null;
}

/** One criterion row of the form: the score as typed (so "4." and "" survive typing) and its note. */
const responseSchema = yup.object({
  criterionId: yup.number().required(),
  score: yup.string().defined().test("score", (value, ctx) => {
    const problem = scoreProblem(value);
    return problem === null || ctx.createError({ message: problem });
  }),
  comment: yup.string().defined().max(NOTE_MAX_LENGTH, EVALUATION_MESSAGES.commentTooLong),
});

/** BR-PEV-006: one rich-text action-plan field, checked in the server's order. */
function actionPlanField(name: ActionPlanFieldName) {
  const field = ACTION_PLAN_FIELDS.find((f) => f.name === name)!;
  return yup.string().defined().test(name, (value, ctx) => {
    const problem = richTextProblem(value, ACTION_PLAN_LIMITS, field.problems);
    return problem === null || ctx.createError({ message: problem });
  });
}

/** What an edit can change (UpdateEvaluationRequestValidator): the scores and notes, and the action plan. */
const editableFields = {
  responses: yup.array(responseSchema).defined().min(1, EVALUATION_MESSAGES.scoresRequired),
  strengths: actionPlanField("strengths"),
  areasForImprovement: actionPlanField("areasForImprovement"),
  additionalRemarks: actionPlanField("additionalRemarks"),
};

/** BR-PEV-006 / BR-SCR-001: Scorecard's header, every criterion scored, the action plan, the supervisor's signature. */
export const evaluationEntrySchema = yup.object({
  departmentId: yup.number().required().min(1, SCORECARD_MESSAGES.departmentRequired),
  /** Required (ISS-001): the Employee list is one roster team's members; not sent. */
  businessUnitId: yup.number().nullable().defined().test("business-unit", SCORECARD_MESSAGES.businessUnitRequired, (value) => value !== null && value > 0),
  employeeId: yup.number().required().min(1, SCORECARD_MESSAGES.employeeRequired),
  evaluationDate: yup.string().defined().required(SCORECARD_MESSAGES.evaluationDateRequired),
  periodStartDate: yup
    .string()
    .defined()
    .test("period", SCORECARD_MESSAGES.periodRequired, (start, ctx) =>
      isValidPeriod(start, (ctx.parent as { periodEndDate?: string }).periodEndDate)),
  periodEndDate: yup.string().defined(),
  ...editableFields,
  supervisorSignature: yup.string().defined().required(SCORECARD_MESSAGES.supervisorSignatureRequired),
});

export type EvaluationEntryValues = yup.InferType<typeof evaluationEntrySchema>;
export type EvaluationResponseValue = EvaluationEntryValues["responses"][number];

export const evaluationEntryDefaults: EvaluationEntryValues = {
  departmentId: 0,
  businessUnitId: null,
  employeeId: 0,
  evaluationDate: "",
  periodStartDate: "",
  periodEndDate: "",
  responses: [],
  strengths: "",
  areasForImprovement: "",
  additionalRemarks: "",
  supervisorSignature: "",
};

/** The detail page's edit (until acknowledged). */
export const evaluationEditSchema = yup.object(editableFields);

export type EvaluationEditValues = yup.InferType<typeof evaluationEditSchema>;
