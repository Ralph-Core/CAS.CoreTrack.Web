import type { RichTextImageMessages, RichTextLimits } from "@shared/coretrack/lib/richText";

/**
 * BR-SCR-007: the Supervisor Comments limits. MUST MATCH `ScorecardRules.SupervisorCommentLimits`
 * (`src/CAS.CoreTrack.Application/Features/Scorecards/ScorecardValidators.cs`); the server checks every save
 * again. Module constants on purpose: the editor's image effect depends on their identity, so they must
 * not be rebuilt on each render.
 */
export const SUPERVISOR_COMMENT_LIMITS: RichTextLimits = {
  maxTextLength: 4000,
  maxImages: 6,
  maxImageBytes: 1_048_576,
  maxImageWidth: 2000,
  maxImageHeight: 4000,
  maxTables: 10,
  maxCells: 600,
  maxTotalLength: 10_000_000,
};

/**
 * What the editor says when it refuses a Supervisor Comments image: `ScorecardMessages`'
 * `SupervisorCommentsTooManyImages`, `SupervisorCommentsBadImage` and `SupervisorCommentsImageTooLarge`, verbatim.
 */
export const SUPERVISOR_COMMENT_IMAGE_MESSAGES: RichTextImageMessages = {
  tooManyImages: "Supervisor comments can hold at most 6 images.",
  badImage: "Images in supervisor comments must be PNG or JPEG.",
  imageTooLarge: "Each image in supervisor comments must be at most 1 MB and 2,000 × 4,000 pixels.",
};

/** The editor features Supervisor Comments turns on (a module constant for the same reason). */
export const SUPERVISOR_COMMENT_FEATURES = { tables: true, images: true } as const;
