import * as yup from "yup";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import {
  ACKNOWLEDGE_FIELDS, COACHING_MESSAGES, COACHING_RICH_LIMITS, CONCERN_FIELDS, MAX_ATTACHMENTS, SPECIFICS_MAX_LENGTH,
  type CoachingRichField, type CoachingRichFieldName,
} from "@features/coaching/lib/richFields";

/**
 * Mirror `CoachingValidators.cs` (`CoachingMessages`, ruling R11) and the service's BR-CCH-002 / BR-CCH-003
 * checks. The server validates every request again; this is for immediate feedback only. Field names match the
 * request DTOs (`perfConcerns`, `supervisorSignature`, `files`, ...) so `applyServerErrors` maps the server's 400
 * keys onto them; the tick keys are renamed first (`remapTickErrors`).
 */

/** BR-CCH-002: "Others" ticked needs text; the old form's wording, "General Coaching" under Follow Through. */
const itemSchema = yup.object({
  categoryId: yup.number().required(),
  categoryCode: yup.string().defined(),
  categoryName: yup.string().defined(),
  itemId: yup.number().required(),
  name: yup.string().defined(),
  requiresExplanation: yup.boolean().required(),
  retired: yup.boolean().required(),
  ticked: yup.boolean().required(),
  specifics: yup
    .string()
    .defined()
    // Only a ticked "Others" row shows (and sends) its text, so only that row is held to the cap: a hidden row
    // can never block the submit (FR M2).
    .test("max", COACHING_MESSAGES.specificsTooLong, (value, ctx) => {
      const row = ctx.parent as { ticked: boolean; requiresExplanation: boolean };
      return !row.ticked || !row.requiresExplanation || value.length <= SPECIFICS_MAX_LENGTH;
    })
    .test("others", (value, ctx) => {
      const row = ctx.parent as { ticked: boolean; requiresExplanation: boolean; categoryCode: string };
      if (!row.ticked || !row.requiresExplanation || value.trim() !== "") return true;
      const message = row.categoryCode.toUpperCase() === "FTC" ? COACHING_MESSAGES.othersGeneralCoaching : COACHING_MESSAGES.others;
      return ctx.createError({ message });
    }),
});

/** One rich field, checked in the server's order (`RichText.Check`). */
function richField<TName extends CoachingRichFieldName>(fields: readonly CoachingRichField<TName>[], name: TName) {
  const field = fields.find((f) => f.name === name)!;
  return yup.string().defined().test(name, (value, ctx) => {
    const problem = richTextProblem(value, COACHING_RICH_LIMITS, field.problems);
    return problem === null || ctx.createError({ message: problem });
  });
}

/** What both the entry and the edit form hold: the ticks, the two rich fields and the new PDFs. */
const contentFields = {
  items: yup.array(itemSchema).defined(),
  perfConcerns: richField(CONCERN_FIELDS, "perfConcerns"),
  supervisorNotes: richField(CONCERN_FIELDS, "supervisorNotes"),
};

/** Ruling R11 (old validation.js): employee, the two concern fields, the supervisor's signature; at most 5 PDFs. */
export const coachingEntrySchema = yup.object({
  /** Narrows the employee list; not sent (the server resolves the saved department from the employee). */
  departmentId: yup.number().required().min(1, COACHING_MESSAGES.departmentRequired),
  /** Required (ISS-001): the Employee list is one roster team's members; not sent. */
  businessUnitId: yup.number().nullable().defined().test("business-unit", COACHING_MESSAGES.businessUnitRequired, (value) => value !== null && value > 0),
  employeeId: yup.number().required().min(1, COACHING_MESSAGES.employeeRequired),
  ...contentFields,
  files: yup.array(yup.mixed<File>().required()).defined().max(MAX_ATTACHMENTS, COACHING_MESSAGES.tooManyFiles),
  supervisorSignature: yup.string().defined().required(COACHING_MESSAGES.supervisorSignatureRequired),
});

export type CoachingEntryValues = yup.InferType<typeof coachingEntrySchema>;

/** The fields the entry and the edit form share; the shared sections are written against this shape. */
export type CoachingContentValues = Pick<CoachingEntryValues, "items" | "perfConcerns" | "supervisorNotes" | "files">;

export const coachingEntryDefaults: CoachingEntryValues = {
  departmentId: 0,
  businessUnitId: null,
  employeeId: 0,
  items: [],
  perfConcerns: "",
  supervisorNotes: "",
  files: [],
  supervisorSignature: "",
};

/**
 * An edit while Pending (`UpdateCoachingRequestValidator`): ticks, the two rich fields, attachments to remove and
 * new PDFs. The cap counts the live attachments after the edit (BR-CCH-003).
 */
export const coachingEditSchema = yup.object({
  ...contentFields,
  removedAttachmentIds: yup.array(yup.number().required()).defined(),
  files: yup
    .array(yup.mixed<File>().required())
    .defined()
    .test("cap", COACHING_MESSAGES.tooManyFiles, (files, ctx) => {
      const { existingCount, removedAttachmentIds } = ctx.parent as { existingCount: number; removedAttachmentIds: number[] };
      return existingCount - removedAttachmentIds.length + files.length <= MAX_ATTACHMENTS;
    }),
  /** The log's live attachments when the page loaded; not sent. */
  existingCount: yup.number().required(),
});

export type CoachingEditValues = yup.InferType<typeof coachingEditSchema>;

/** BR-CCH-004: response, commitment and signature, all required. */
export const acknowledgeSchema = yup.object({
  employeeResponse: richField(ACKNOWLEDGE_FIELDS, "employeeResponse"),
  employeeCommitment: richField(ACKNOWLEDGE_FIELDS, "employeeCommitment"),
  signature: yup.string().defined().required(COACHING_MESSAGES.employeeSignatureRequired),
});

export type AcknowledgeValues = yup.InferType<typeof acknowledgeSchema>;

export const acknowledgeDefaults: AcknowledgeValues = { employeeResponse: "", employeeCommitment: "", signature: "" };
