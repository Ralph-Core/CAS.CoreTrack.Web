/**
 * The PIP's messages and rich-text limits, word for word from `PipMessages` / `PipRules`
 * (`Application/Features/Pips/PipValidators.cs`, `PipRules.cs`), so the client shows the same text whichever side
 * refuses. Module constants on purpose: RichTextField's image effect depends on their identity.
 */
import type { RichTextImageMessages, RichTextProblemMessages } from "@shared/coretrack/lib/richText";
import { SUPERVISOR_COMMENT_LIMITS } from "@features/scorecards/lib/commentLimits";

/** `PipRules.RichTextLimits = ScorecardRules.SupervisorCommentLimits`. */
export const PIP_RICH_LIMITS = SUPERVISOR_COMMENT_LIMITS;

/** Tables and images, as the old editors (`withTable`, pasted screenshots). */
export const PIP_RICH_FEATURES = { tables: true, images: true } as const;

export const PIP_MESSAGES = {
  departmentRequired: "Department is required",
  businessUnitRequired: "Business Unit is required",
  employeeRequired: "Employee is required",
  l1ManagerRequired: "L1 Manager is required",
  l2ManagerRequired: "L2 Manager is required",
  periodStartRequired: "Period Start is required",
  periodEndRequired: "Period End is required",
  periodEndBeforeStart: "Period End cannot be before Period Start",
  periodTooLong: "The PIP period is too long: the review length must be at most 999.99 weeks.",
  durationStartRequired: "Duration Start is required",
  durationEndRequired: "Duration End is required",
  durationEndBeforeStart: "Duration End cannot be before Duration Start",
  firstMonthReviewRequired: "1st Month Review is required",
  supervisorSignatureRequired: "Supervisor signature is required",
  employeeSignatureRequired: "Employee signature is required",
  issueRequired: "Performance Issue is required",
  issueDetailsRequired: "Performance Issue Detail is required",
  atLeastOneIssue: "At least one performance issue with details is required",
  tooManyIssues: "A PIP holds at most 20 performance issues.",
  checkInDateRequired: "Check-in date is required",
  weeklyCheckoutDateRequired: "Weekly check-out date is required",
  evaluationStartRequired: "Evaluation period start is required",
  evaluationEndRequired: "Evaluation period end is required",
  evaluationEndBeforeStart: "Evaluation period end cannot be before its start",
  managerSignatureRequired: "Manager/Team Leader signature is required",
  noteRequired: "Notes are required",
} as const;

export interface PipRichMessages {
  problems: RichTextProblemMessages;
  images: RichTextImageMessages;
}

/**
 * `PipMessages.RichText(label, required)`. `required: null` leaves emptiness to the caller (an issue card may be
 * empty as a whole).
 *
 * @example
 * richMessages("The note", "Notes are required").images.badImage // → "Images in the note must be PNG or JPEG."
 */
function richMessages(label: string, required: string | null): PipRichMessages {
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

/** One issue card's fields; emptiness is judged per card (both empty = dropped, one empty = refused). */
export const ISSUE_MESSAGES = richMessages("Performance issue", null);
export const ISSUE_DETAILS_MESSAGES = richMessages("Performance issue detail", null);
/** A check-in note: required on every objective. */
export const NOTE_MESSAGES = richMessages("The note", PIP_MESSAGES.noteRequired);
