/**
 * The Developmental Action Plan's three rich-text fields (BR-PEV-006; old DevelopmentalActionPlan.jsx):
 * labels, order, required flags and placeholders from the old form, limits and messages from the
 * server. `EvaluationMessages.RichText(label, required)` builds the server's wording; this mirrors it
 * word for word. Module constants on purpose: RichTextField's image effect depends on their identity.
 */
import type { RichTextImageMessages, RichTextProblemMessages } from "@shared/coretrack/lib/richText";
import { SUPERVISOR_COMMENT_LIMITS } from "@features/scorecards/lib/commentLimits";

/** `EvaluationRules.RichTextLimits = ScorecardRules.SupervisorCommentLimits` on the server. */
export const ACTION_PLAN_LIMITS = SUPERVISOR_COMMENT_LIMITS;

/** Tables and images, as Supervisor Comments (the old editor took images). */
export const ACTION_PLAN_FEATURES = { tables: true, images: true } as const;

export type ActionPlanFieldName = "strengths" | "areasForImprovement" | "additionalRemarks";

export interface ActionPlanField {
  name: ActionPlanFieldName;
  /** Shown above the editor (old form label). */
  label: string;
  required: boolean;
  placeholder: string;
  problems: RichTextProblemMessages;
  images: RichTextImageMessages;
}

/**
 * `EvaluationMessages.RichText(label, required)`.
 *
 * @example
 * messagesFor("Areas for improvement", "Areas for improvement are required.").images.badImage
 * // → "Images in areas for improvement must be PNG or JPEG."
 */
function messagesFor(label: string, required: string | null): Pick<ActionPlanField, "problems" | "images"> {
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

/** `EvaluationMessages.StrengthsRequired` / `AreasForImprovementRequired` (old formSchema.js:61-72). */
export const STRENGTHS_REQUIRED = "Strengths are required.";
export const AREAS_FOR_IMPROVEMENT_REQUIRED = "Areas for improvement are required.";

/** In the old form's order. */
export const ACTION_PLAN_FIELDS: readonly ActionPlanField[] = [
  {
    name: "strengths", label: "Strengths", required: true, placeholder: "Enter employee strengths...",
    ...messagesFor("Strengths", STRENGTHS_REQUIRED),
  },
  {
    name: "areasForImprovement", label: "Areas for Improvement", required: true, placeholder: "Enter areas for improvement...",
    ...messagesFor("Areas for improvement", AREAS_FOR_IMPROVEMENT_REQUIRED),
  },
  {
    name: "additionalRemarks", label: "Additional Remarks", required: false, placeholder: "Enter additional remarks...",
    ...messagesFor("Additional remarks", null), // optional (formSchema.js:73)
  },
];
