import * as yup from "yup";
import { analyzeRichText, isEmptyRichText, isRichHtml, plainTextToHtml } from "@shared/coretrack/lib/richText";
import { SUPERVISOR_COMMENT_IMAGE_MESSAGES, SUPERVISOR_COMMENT_LIMITS } from "@features/scorecards/lib/commentLimits";

/**
 * Mirror `ScorecardValidators.cs` (the old form's messages, `ScorecardMessages`). The server
 * validates every request again; this is for immediate feedback only. Field names match the
 * request DTOs, so `applyServerErrors` maps the server's 400 keys onto them
 * (`PeriodStartDate` carries the one period message).
 */
export const SCORECARD_MESSAGES = {
  departmentRequired: "Campaign/Department is required.",
  employeeRequired: "Employee is required.",
  evaluationDateRequired: "Evaluation date is required.",
  periodRequired: "Evaluation period is required.",
  supervisorCommentsRequired: "Supervisor comments are required.",
  supervisorCommentsTooLong: "Supervisor comments must be 4,000 characters or fewer.",
  supervisorCommentsTooManyTables: "Supervisor comments can hold at most 10 tables and 600 cells.",
  supervisorCommentsTooLarge: "Supervisor comments are too large. Remove some images or tables.",
  supervisorSignatureRequired: "Supervisor signature is required.",
  agentCommentsRequired: "Agent comments/commitments are required.",
  employeeSignatureRequired: "Employee signature is required.",
} as const;

/** True when both ends are `YYYY-MM-DD` and start <= end (BR-SCR-001; ISO dates compare as text). */
export function isValidPeriod(start: string | null | undefined, end: string | null | undefined): boolean {
  const iso = /^\d{4}-\d{2}-\d{2}$/;
  return !!start && !!end && iso.test(start) && iso.test(end) && start <= end;
}

/**
 * The first Supervisor Comments problem in the server's order (`RichText.Check`): required, visible text,
 * image count, tables and cells, total length; null when there is none. Plain text is measured as the
 * paragraphs the server turns it into. Each image's type and size is the editor's check (it refuses them on
 * insert), so images are not decoded here; "formatting that cannot be saved" comes only from the server's 400.
 *
 * @example
 * supervisorCommentProblem("")                  // → "Supervisor comments are required."
 * supervisorCommentProblem("<p>Keep it up</p>") // → null
 */
export function supervisorCommentProblem(value: string | null | undefined): string | null {
  const limits = SUPERVISOR_COMMENT_LIMITS;
  const html = value && isRichHtml(value) ? value : plainTextToHtml(value ?? "");
  // BR-SCR-007: a comment that is only a table or only a screenshot is filled.
  if (isEmptyRichText(html)) return SCORECARD_MESSAGES.supervisorCommentsRequired;
  const measured = analyzeRichText(html);
  if (measured.textLength > limits.maxTextLength) return SCORECARD_MESSAGES.supervisorCommentsTooLong;
  if (measured.images > limits.maxImages) return SUPERVISOR_COMMENT_IMAGE_MESSAGES.tooManyImages;
  if (measured.tables > limits.maxTables || measured.cells > limits.maxCells) {
    return SCORECARD_MESSAGES.supervisorCommentsTooManyTables;
  }
  if (measured.totalLength > limits.maxTotalLength) return SCORECARD_MESSAGES.supervisorCommentsTooLarge;
  return null;
}

/** BR-SCR-001: department, employee, evaluation date, period, supervisor comments and signature. */
export const scorecardEntrySchema = yup.object({
  departmentId: yup.number().required().min(1, SCORECARD_MESSAGES.departmentRequired),
  /** Optional filter for the employee list; not sent. */
  businessUnitId: yup.number().nullable().defined(),
  employeeId: yup.number().required().min(1, SCORECARD_MESSAGES.employeeRequired),
  evaluationDate: yup.string().defined().required(SCORECARD_MESSAGES.evaluationDateRequired),
  // One message for a missing end, a missing start or start after end, on the start field (server key).
  periodStartDate: yup
    .string()
    .defined()
    .test("period", SCORECARD_MESSAGES.periodRequired, (start, ctx) =>
      isValidPeriod(start, (ctx.parent as { periodEndDate?: string }).periodEndDate)),
  periodEndDate: yup.string().defined(),
  // BR-SCR-007: the editor's HTML. An empty editor, or only spaces, is missing (formSchema.js:59).
  supervisorComments: yup.string().defined().test("supervisor-comments", (value, ctx) => {
    const problem = supervisorCommentProblem(value);
    return problem === null || ctx.createError({ message: problem });
  }),
  supervisorSignature: yup.string().defined().required(SCORECARD_MESSAGES.supervisorSignatureRequired),
});

export type ScorecardEntryValues = yup.InferType<typeof scorecardEntrySchema>;

export const scorecardEntryDefaults: ScorecardEntryValues = {
  departmentId: 0,
  businessUnitId: null,
  employeeId: 0,
  evaluationDate: "",
  periodStartDate: "",
  periodEndDate: "",
  supervisorComments: "",
  supervisorSignature: "",
};

/** BR-SCR-004: comments or commitments, and a signature. */
export const acknowledgeSchema = yup.object({
  agentComments: yup.string().defined().trim().required(SCORECARD_MESSAGES.agentCommentsRequired),
  signature: yup.string().defined().required(SCORECARD_MESSAGES.employeeSignatureRequired),
});

export type AcknowledgeValues = yup.InferType<typeof acknowledgeSchema>;

export const acknowledgeDefaults: AcknowledgeValues = {
  agentComments: "",
  signature: "",
};
