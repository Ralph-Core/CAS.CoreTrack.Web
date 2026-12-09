import * as yup from "yup";
import { richTextProblem } from "@shared/coretrack/lib/richText";
import { levelsWithoutItem, type OffenseItemTick } from "@features/violationReports/lib/cascade";
import {
  EMPLOYEE_COMMENTS_FIELD, OVR_MESSAGES, OVR_RICH_LIMITS, OVR_RULES, WRITE_UP_FIELDS, type OvrRichField, type OvrWriteUpName,
} from "@features/violationReports/lib/messages";

/**
 * Mirror `OvrValidators.cs` and the service's checks (`OvrCascade.Resolve`, `OvrContent`). The server validates every
 * request again; this is immediate feedback only. Field names match the request DTOs (`violations`,
 * `offenseLevelIds`, `discussionSummary`, ...) so `applyServerErrors` maps the server's 400 keys onto them; the
 * indexed tick keys and `TeamLeadIds` are renamed first (`lib/formErrors.ts`).
 */

/** One rich field, checked in the server's order (`RichText.Check`). */
function richField(spec: OvrRichField) {
  return yup.string().defined().test(spec.name, (value, ctx) => {
    const problem = richTextProblem(value, OVR_RICH_LIMITS, spec.problems);
    return problem === null || ctx.createError({ message: problem });
  });
}

/** BR-OVR-002: "Please specify:" on a RequiresExplanation tick, trimmed, within its column. */
const specifics = (max: number, tooLong: string) =>
  yup.string().defined().test("specifics", (value, ctx) => {
    if (!(ctx.parent as { requiresExplanation: boolean }).requiresExplanation) return true;
    if (value.trim() === "") return ctx.createError({ message: OVR_MESSAGES.specificsRequired });
    return value.trim().length <= max || ctx.createError({ message: tooLong });
  });

const violationTick = yup.object({
  violationTypeId: yup.number().required(),
  requiresExplanation: yup.boolean().required(),
  specifics: specifics(OVR_RULES.maxViolationSpecificsLength, OVR_MESSAGES.violationSpecificsTooLong),
});

const offenseItemTick = yup.object({
  offenseItemId: yup.number().required(),
  offenseLevelId: yup.number().required(),
  requiresExplanation: yup.boolean().required(),
  specifics: specifics(OVR_RULES.maxOffenseSpecificsLength, OVR_MESSAGES.offenseSpecificsTooLong),
});

const writeUp = (name: OvrWriteUpName) => richField(WRITE_UP_FIELDS.find((f) => f.name === name)!);

/** BR-OVR-002: never the employee on the report (the employee field is on both forms, sent on create only). */
const notSubject = (value: number, ctx: yup.TestContext) =>
  !value || value !== (ctx.parent as { employeeId: number }).employeeId || ctx.createError({ message: OVR_MESSAGES.teamLeadIsSubject });

/** What the entry and the edit form share (BR-OVR-001, BR-OVR-002, BR-OVR-003). */
const reportFields = {
  employeeId: yup.number().required().min(1, OVR_MESSAGES.employeeRequired),
  // BR-OVR-002: one or two team leads, distinct, never the employee (`TeamLeadIds`).
  teamLead1Id: yup.number().required().min(1, OVR_MESSAGES.teamLeadRequired).test("subject", notSubject),
  teamLead2Id: yup
    .number()
    .required()
    .test("subject", notSubject)
    .test("repeated", OVR_MESSAGES.teamLeadRepeated, (value, ctx) => !value || value !== (ctx.parent as { teamLead1Id: number }).teamLead1Id),
  violations: yup.array(violationTick).defined(),
  offenseLevelIds: yup
    .array(yup.number().required())
    .defined()
    // Ruling R14: a level is stored only through its policy violations, so each ticked level needs one.
    .test("level-items", function test(levels) {
      const items = (this.parent as { offenseItems: OffenseItemTick[] }).offenseItems;
      const missing = levelsWithoutItem({ offenseLevelIds: levels, offenseItems: items });
      return missing.length === 0 || this.createError({ path: `offenseLevelIds[${missing[0]}]`, message: OVR_MESSAGES.levelWithoutItem });
    }),
  offenseItems: yup.array(offenseItemTick).defined(),
  sanctionTypeIds: yup.array(yup.number().required()).defined(),
  discussionSummary: writeUp("discussionSummary"),
  violationSummary: writeUp("violationSummary"),
  supervisorCommentsCommitments: writeUp("supervisorCommentsCommitments"),
  additionalNotes: writeUp("additionalNotes"),
};

/**
 * Data entry: Department and Business Unit (the roster team) narrow the employee list and are not sent; the supervisor
 * signature is optional (BR-OVR-003).
 */
export const ovrEntrySchema = yup.object({
  departmentId: yup.number().required().min(1, OVR_MESSAGES.departmentRequired),
  businessUnitId: yup.number().nullable().defined().test("business-unit", OVR_MESSAGES.businessUnitRequired, (value) => value !== null && value > 0),
  ...reportFields,
  supervisorSignature: yup.string().defined(),
});

export type OvrEntryValues = yup.InferType<typeof ovrEntrySchema>;

/** Edit until the employee signs (BR-SIG-002): the employee is shown, not changed; there is no signature step. */
export const ovrEditSchema = yup.object(reportFields);

export type OvrEditValues = yup.InferType<typeof ovrEditSchema>;

/** The fields both forms carry; the shared sections are written against this shape. */
export type OvrContentValues = OvrEditValues;

export const ovrContentDefaults: OvrContentValues = {
  employeeId: 0,
  teamLead1Id: 0,
  teamLead2Id: 0,
  violations: [],
  offenseLevelIds: [],
  offenseItems: [],
  sanctionTypeIds: [],
  discussionSummary: "",
  violationSummary: "",
  supervisorCommentsCommitments: "",
  additionalNotes: "",
};

/** BR-OVR-004: the subject's comments and signature, both required. */
export const ovrAcknowledgeSchema = yup.object({
  employeeCommentsCommitments: richField(EMPLOYEE_COMMENTS_FIELD),
  signature: yup.string().defined().required(OVR_MESSAGES.employeeSignatureRequired),
});

export type OvrAcknowledgeValues = yup.InferType<typeof ovrAcknowledgeSchema>;
