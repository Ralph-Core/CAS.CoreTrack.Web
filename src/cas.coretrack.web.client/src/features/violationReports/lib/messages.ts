/**
 * The OVR's messages, labels and rich-text limits, word for word from `OvrMessages` / `OvrRules`
 * (`Application/Features/Ovr/OvrValidators.cs`), so the client shows the same text whichever side refuses.
 * Module constants on purpose: RichTextField's image effect depends on their identity.
 */
import type { RichTextImageMessages, RichTextProblemMessages } from "@shared/coretrack/lib/richText";
import { SUPERVISOR_COMMENT_LIMITS } from "@features/scorecards/lib/commentLimits";

/** `OvrRules.RichTextLimits = ScorecardRules.SupervisorCommentLimits`. */
export const OVR_RICH_LIMITS = SUPERVISOR_COMMENT_LIMITS;

/** Tables and images, as PIP's and Coaching's editors. */
export const OVR_RICH_FEATURES = { tables: true, images: true } as const;

/** `OvrRules`. */
export const OVR_RULES = {
  maxTeamLeads: 2,
  maxViolationSpecificsLength: 500,
  maxOffenseSpecificsLength: 300,
} as const;

/** `OvrMessages`. */
export const OVR_MESSAGES = {
  departmentRequired: "Department is required",
  businessUnitRequired: "Business Unit is required",
  employeeRequired: "Employee is required",
  teamLeadRequired: "Team Lead is required",
  tooManyTeamLeads: "Select up to 2 team leads.",
  teamLeadRepeated: "Select each team lead once.",
  teamLeadIsSubject: "The employee on the report cannot be their own team lead.",
  levelWithoutItem: "Tick a policy violation under this offense level.",
  specificsRequired: "Please specify.",
  violationSpecificsTooLong: "The details must be 500 characters or fewer.",
  offenseSpecificsTooLong: "The details must be 300 characters or fewer.",
  employeeSignatureRequired: "Employee signature is required",
  supervisorSignatureRequired: "Supervisor signature is required",
} as const;

export type OvrWriteUpName = "discussionSummary" | "violationSummary" | "supervisorCommentsCommitments" | "additionalNotes";

export interface OvrRichField<TName extends string = string> {
  name: TName;
  /** The old form's label (DataEntry.jsx:308-343). */
  label: string;
  placeholder: string;
  problems: RichTextProblemMessages;
  images: RichTextImageMessages;
}

/**
 * `OvrMessages.RichText(label, required)`. The server does not lower-case the label inside the image messages.
 *
 * @example
 * richMessages("Summary of Violation", "Summary of Violation is required").images.badImage
 * // → "Images in Summary of Violation must be PNG or JPEG."
 */
function richMessages(label: string, required: string): Pick<OvrRichField, "problems" | "images"> {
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
      badImage: `Images in ${label} must be PNG or JPEG.`,
      imageTooLarge: `Each image in ${label} must be at most 1 MB and 2,000 × 4,000 pixels.`,
    },
  };
}

function field<TName extends string>(name: TName, label: string, placeholder: string): OvrRichField<TName> {
  return { name, label, placeholder, ...richMessages(label, `${label} is required`) };
}

/** BR-OVR-003: the four write-ups required at create, in the old form's order. */
export const WRITE_UP_FIELDS: readonly OvrRichField<OvrWriteUpName>[] = [
  field("discussionSummary", "Summary of Discussion", "What was discussed with the employee..."),
  field("violationSummary", "Summary of Violation", "What happened, when and where..."),
  field("supervisorCommentsCommitments", "Supervisor Comments and Commitments", "Your comments and commitments..."),
  field("additionalNotes", "Note, Follow-up review plan date(s), etc.", "Follow-up plan and review dates..."),
];

/** BR-OVR-004: the employee's own box on the acknowledgement page. */
export const EMPLOYEE_COMMENTS_FIELD: OvrRichField<"employeeCommentsCommitments"> = field(
  "employeeCommentsCommitments", "Employee Comments and Commitments", "Your comments and commitments...",
);
