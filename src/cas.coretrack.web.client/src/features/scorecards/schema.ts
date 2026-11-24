import * as yup from "yup";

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
  supervisorSignatureRequired: "Supervisor signature is required.",
  agentCommentsRequired: "Agent comments/commitments are required.",
  employeeSignatureRequired: "Employee signature is required.",
} as const;

/** True when both ends are `YYYY-MM-DD` and start <= end (BR-SCR-001; ISO dates compare as text). */
export function isValidPeriod(start: string | null | undefined, end: string | null | undefined): boolean {
  const iso = /^\d{4}-\d{2}-\d{2}$/;
  return !!start && !!end && iso.test(start) && iso.test(end) && start <= end;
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
  // formSchema.js:59 trims first: comments of spaces are missing.
  supervisorComments: yup.string().defined().trim().required(SCORECARD_MESSAGES.supervisorCommentsRequired),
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
