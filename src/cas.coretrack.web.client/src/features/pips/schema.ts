import * as yup from "yup";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { MAX_REVIEW_LENGTH, reviewLengthWeeks } from "@features/pips/lib/reviewLength";
import { DEFAULT_MAX_ISSUES, hasCompleteIssue, isBlankRich, type IssueCardValue } from "@features/pips/lib/issues";
import {
  ISSUE_DETAILS_MESSAGES, ISSUE_MESSAGES, NOTE_MESSAGES, PIP_MESSAGES, PIP_RICH_LIMITS, type PipRichMessages,
} from "@features/pips/lib/messages";

/**
 * Mirror `PipValidators.cs` and the service's issue and note checks (`PipContent`). The server validates every
 * request again; this is for immediate feedback only. Field names match the request DTOs (`l1ManagerId`,
 * `periodEnd`, `supervisorSignature`, ...) so `applyServerErrors` maps the server's 400 keys onto them; the
 * index-keyed issue keys and the `Notes.{objectiveId}` keys are renamed first (`lib/issues.ts`, `lib/checkIn.ts`).
 */

const requiredDate = (message: string) => yup.string().defined().required(message);

/** "End" not before "start" (dates are `yyyy-MM-dd`, so string order is date order). */
const notBefore = (startField: string, message: string) =>
  function test(this: yup.TestContext, end: string | undefined) {
    const start = (this.parent as Record<string, string>)[startField];
    return !start || !end || end >= start || this.createError({ message });
  };

/** One issue field (BR-PIP-002): a card with both fields empty is fine (dropped); one empty field is refused. */
function issueField(own: keyof IssueCardValue, other: keyof IssueCardValue, required: string, messages: PipRichMessages) {
  return yup.string().defined().test(own, (value, ctx) => {
    const row = ctx.parent as IssueCardValue;
    if (isBlankRich(value) && isBlankRich(row[other])) return true;
    const problem = isBlankRich(value) ? required : richTextProblem(value, PIP_RICH_LIMITS, messages.problems);
    return problem === null || ctx.createError({ message: problem });
  });
}

const issueSchema = yup.object({
  issue: issueField("issue", "issueDetails", PIP_MESSAGES.issueRequired, ISSUE_MESSAGES),
  issueDetails: issueField("issueDetails", "issue", PIP_MESSAGES.issueDetailsRequired, ISSUE_DETAILS_MESSAGES),
});

/** What the entry and the edit form share (ruling R7, BR-PIP-001, BR-PIP-002). */
const pipFields = {
  l1ManagerId: yup.number().required().min(1, PIP_MESSAGES.l1ManagerRequired),
  l2ManagerId: yup.number().required().min(1, PIP_MESSAGES.l2ManagerRequired),
  periodStart: requiredDate(PIP_MESSAGES.periodStartRequired),
  periodEnd: requiredDate(PIP_MESSAGES.periodEndRequired)
    .test("order", notBefore("periodStart", PIP_MESSAGES.periodEndBeforeStart))
    // BR-PIP-001: the review length must fit DECIMAL(5,2).
    .test("length", PIP_MESSAGES.periodTooLong, function test(end) {
      const weeks = reviewLengthWeeks((this.parent as { periodStart: string }).periodStart, end);
      return weeks === null || weeks <= MAX_REVIEW_LENGTH;
    }),
  durationStart: requiredDate(PIP_MESSAGES.durationStartRequired),
  durationEnd: requiredDate(PIP_MESSAGES.durationEndRequired).test("order", notBefore("durationStart", PIP_MESSAGES.durationEndBeforeStart)),
  firstMonthEndReview: requiredDate(PIP_MESSAGES.firstMonthReviewRequired),
  /** Optional (old validation.js). */
  secondMonthEndReview: yup.string().defined(),
  issues: yup
    .array(issueSchema)
    .defined()
    .max(DEFAULT_MAX_ISSUES, PIP_MESSAGES.tooManyIssues)
    .test("complete", PIP_MESSAGES.atLeastOneIssue, (cards) => hasCompleteIssue(cards ?? [])),
};

/** Data entry: Department (filters the employee list; not sent), Business Unit (filter), Employee, then the PIP. */
export const pipEntrySchema = yup.object({
  departmentId: yup.number().required().min(1, PIP_MESSAGES.departmentRequired),
  // Required (ISS-001): the Employee list is one roster team's members; not sent.
  businessUnitId: yup.number().nullable().defined().test("business-unit", PIP_MESSAGES.businessUnitRequired, (value) => value !== null && value > 0),
  employeeId: yup.number().required().min(1, PIP_MESSAGES.employeeRequired),
  ...pipFields,
  supervisorSignature: yup.string().defined().required(PIP_MESSAGES.supervisorSignatureRequired),
});

export type PipEntryValues = yup.InferType<typeof pipEntrySchema>;

/** Edit while the employee has not signed the PIP (ruling R9): employee, department and signature stay. */
export const pipEditSchema = yup.object(pipFields);

export type PipEditValues = yup.InferType<typeof pipEditSchema>;

/** The fields both PIP forms carry; the shared sections are written against this shape. */
export type PipContentValues = PipEditValues;

export const pipContentDefaults: Omit<PipContentValues, "issues"> = {
  l1ManagerId: 0,
  l2ManagerId: 0,
  periodStart: "",
  periodEnd: "",
  durationStart: "",
  durationEnd: "",
  firstMonthEndReview: "",
  secondMonthEndReview: "",
};

const noteSchema = yup.object({
  objectiveId: yup.number().required(),
  name: yup.string().defined(),
  notes: yup.string().defined().test("notes", (value, ctx) => {
    const problem = richTextProblem(value, PIP_RICH_LIMITS, NOTE_MESSAGES.problems);
    return problem === null || ctx.createError({ message: problem });
  }),
});

/** Editing a check-in (BR-PIP-003): the four dates and a note on every recorded objective. */
export const checkInEditSchema = yup.object({
  checkInDate: requiredDate(PIP_MESSAGES.checkInDateRequired),
  weeklyCheckoutDate: requiredDate(PIP_MESSAGES.weeklyCheckoutDateRequired),
  evaluationStart: requiredDate(PIP_MESSAGES.evaluationStartRequired),
  evaluationEnd: requiredDate(PIP_MESSAGES.evaluationEndRequired)
    .test("order", notBefore("evaluationStart", PIP_MESSAGES.evaluationEndBeforeStart)),
  notes: yup.array(noteSchema).defined(),
  managerSignature: yup.string().defined(),
});

/** A new check-in: as the edit, plus the Manager / Team Leader signature (BR-PIP-006). */
export const checkInCreateSchema = checkInEditSchema.shape({
  managerSignature: yup.string().defined().required(PIP_MESSAGES.managerSignatureRequired),
});
