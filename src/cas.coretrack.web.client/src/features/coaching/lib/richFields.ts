/**
 * Coaching's four rich-text fields (ruling R6, BR-CCH-004): labels from the old form and acknowledgement page,
 * limits and messages from the server. `CoachingMessages.RichText(label, required)` builds the server's wording;
 * this mirrors it word for word. Module constants on purpose: RichTextField's image effect depends on their
 * identity.
 */
import type { RichTextImageMessages, RichTextProblemMessages } from "@shared/coretrack/lib/richText";
import { SUPERVISOR_COMMENT_LIMITS } from "@features/scorecards/lib/commentLimits";

/** `CoachingRules.RichTextLimits = ScorecardRules.SupervisorCommentLimits` on the server. */
export const COACHING_RICH_LIMITS = SUPERVISOR_COMMENT_LIMITS;

/** Tables and images, as the old editors (`Field.Editor withTable`). */
export const COACHING_RICH_FEATURES = { tables: true, images: true } as const;

export type CoachingRichFieldName = "perfConcerns" | "supervisorNotes" | "employeeResponse" | "employeeCommitment";

export interface CoachingRichField<TName extends CoachingRichFieldName = CoachingRichFieldName> {
  name: TName;
  /** Shown above the editor (old form label). */
  label: string;
  placeholder: string;
  problems: RichTextProblemMessages;
  images: RichTextImageMessages;
}

/** `CoachingMessages` required texts (old validation.js and EmployeeAcknowledgement.jsx, verbatim). */
export const COACHING_MESSAGES = {
  departmentRequired: "Campaign/Department is required.",
  businessUnitRequired: "Business Unit is required.",
  employeeRequired: "Employee Name is required.",
  perfConcernsRequired: "Performance Concerns or Issues are required.",
  supervisorNotesRequired: "Supervisor Notes are required.",
  supervisorSignatureRequired: "Supervisor signature is required.",
  employeeResponseRequired: "Employee response is required",
  employeeCommitmentRequired: "Employee commitment is required",
  employeeSignatureRequired: "Employee signature is required",
  othersGeneralCoaching: "Please specify General Coaching.",
  others: "Please specify.",
  specificsTooLong: "Each \"Others\" text must be 4,000 characters or fewer.",
  tooManyFiles: "A coaching log holds at most 5 supporting documents.",
} as const;

/** `CoachingRules.MaxAttachments`: live PDFs per log (BR-CCH-003, ruling R3). */
export const MAX_ATTACHMENTS = 5;

/** `CoachingRules.MaxSpecificsLength`: one "Others" text. */
export const SPECIFICS_MAX_LENGTH = 4000;

/**
 * `CoachingMessages.RichText(label, required)`.
 *
 * @example
 * messagesFor("Supervisor notes", "Supervisor Notes are required.").images.badImage
 * // → "Images in supervisor notes must be PNG or JPEG."
 */
function messagesFor(label: string, required: string): Pick<CoachingRichField, "problems" | "images"> {
  const lower = label.toLowerCase();
  return {
    problems: {
      required,
      textTooLong: `${label} must be 4,000 characters or fewer.`,
      tooManyImages: `${label} can hold at most 6 images.`,
      tooManyTables: `${label} can hold at most 10 tables and 600 cells.`,
      tooLarge: `${label} is too large. Remove some images or tables.`,
    },
    images: {
      tooManyImages: `${label} can hold at most 6 images.`,
      badImage: `Images in ${lower} must be PNG or JPEG.`,
      imageTooLarge: `Each image in ${lower} must be at most 1 MB and 2,000 × 4,000 pixels.`,
    },
  };
}

/** "Concern / Issue / Incident" (ruling R6): both required, in the old form's order. */
export const CONCERN_FIELDS: readonly CoachingRichField<"perfConcerns" | "supervisorNotes">[] = [
  {
    name: "perfConcerns",
    label: "Describe performance concerns or issues (be specific and include dates and examples).",
    placeholder: "Enter the concern, issue or incident...",
    ...messagesFor("Performance concerns", COACHING_MESSAGES.perfConcernsRequired),
  },
  {
    name: "supervisorNotes", label: "Supervisor Notes", placeholder: "Enter supervisor notes...",
    ...messagesFor("Supervisor notes", COACHING_MESSAGES.supervisorNotesRequired),
  },
];

/** The acknowledgement's two fields (old EmployeeAcknowledgement.jsx: EMPLOYEE RESPONSE, EMPLOYEE COMMITMENT). */
export const ACKNOWLEDGE_FIELDS: readonly CoachingRichField<"employeeResponse" | "employeeCommitment">[] = [
  {
    name: "employeeResponse", label: "Employee Response", placeholder: "Enter your response...",
    ...messagesFor("Employee response", COACHING_MESSAGES.employeeResponseRequired),
  },
  {
    name: "employeeCommitment", label: "Employee Commitment", placeholder: "Enter your commitment...",
    ...messagesFor("Employee commitment", COACHING_MESSAGES.employeeCommitmentRequired),
  },
];
