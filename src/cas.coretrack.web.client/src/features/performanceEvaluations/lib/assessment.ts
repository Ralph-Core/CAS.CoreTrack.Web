/**
 * Pure mapping between the evaluation form (a template, or a saved evaluation's sections) and the
 * form's flat list of criterion rows, plus the live score preview. No React.
 */
import { overallScore, ratingBand, type ScoringSection } from "@shared/coretrack/lib/scoring";
import type { EvaluationResponseValue, EvaluationEditValues } from "@features/performanceEvaluations/schema";
import type {
  EvaluationDetailDto, EvaluationRatingBandDto, EvaluationScoreRequest, EvaluationTemplateDto,
} from "@features/performanceEvaluations/types";

/** One section as the Performance Assessment shows it, from a template or from a saved evaluation. */
export interface AssessmentSection {
  sectionId: number;
  title: string;
  description?: string | null;
  /** The live weight (a new evaluation) or the SAVED one (BR-PEV-008); 30 = 30%. */
  percentage: number;
  criteria: { criterionId: number; name: string; description?: string | null }[];
  /** The saved, unrounded weighted contribution; absent on a new evaluation. */
  savedRating?: number;
}

export function sectionsFromTemplate(template: EvaluationTemplateDto): AssessmentSection[] {
  return template.sections.map((s) => ({
    sectionId: s.sectionId, title: s.title, description: s.description, percentage: s.percentage,
    criteria: s.criteria.map((c) => ({ criterionId: c.criterionId, name: c.criterionName, description: c.description })),
  }));
}

/** The saved sections with their saved weights; the live template is never read (BR-PEV-008). */
export function sectionsFromDetail(record: EvaluationDetailDto): AssessmentSection[] {
  return record.sections.map((s) => ({
    sectionId: s.sectionId, title: s.title, description: s.description, percentage: s.percentage, savedRating: s.rating,
    criteria: s.items.map((i) => ({ criterionId: i.criterionId, name: i.criterionName, description: i.description })),
  }));
}

/**
 * One row per criterion, in display order. Scores and notes already typed for a criterion that is
 * still on the form are kept, so a re-fetched template does not wipe them.
 *
 * @example
 * responsesFor([{ criteria: [{ criterionId: 1 }, { criterionId: 2 }] }], [{ criterionId: 2, score: "4", comment: "ok" }])
 * // → [{ criterionId: 1, score: "", comment: "" }, { criterionId: 2, score: "4", comment: "ok" }]
 */
export function responsesFor(
  sections: readonly Pick<AssessmentSection, "criteria">[],
  previous: readonly EvaluationResponseValue[] = [],
): EvaluationResponseValue[] {
  return sections.flatMap((s) => s.criteria).map(({ criterionId }) => {
    const kept = previous.find((r) => r.criterionId === criterionId);
    return { criterionId, score: kept?.score ?? "", comment: kept?.comment ?? "" };
  });
}

/** The edit form's values from a saved evaluation: its scores and notes, and its action plan. */
export function editValuesFrom(record: EvaluationDetailDto): EvaluationEditValues {
  return {
    responses: record.sections.flatMap((s) => s.items).map((i) => ({
      criterionId: i.criterionId, score: String(i.score), comment: i.comment ?? "",
    })),
    strengths: record.strengths ?? "",
    areasForImprovement: record.areasForImprovement ?? "",
    additionalRemarks: record.additionalRemarks ?? "",
  };
}

/** The request's `responses`: every criterion once; a blank note is sent as null. */
export function toScoreRequests(responses: readonly EvaluationResponseValue[]): EvaluationScoreRequest[] {
  return responses.map((r) => ({
    criterionId: r.criterionId,
    score: r.score.trim() === "" ? null : Number(r.score),
    comment: r.comment.trim() === "" ? null : r.comment,
  }));
}

/** The sections with the typed scores, for `scoring.ts`. Blank or invalid entries are left out. */
export function scoringSections(
  sections: readonly AssessmentSection[],
  responses: readonly EvaluationResponseValue[] | undefined,
): ScoringSection[] {
  const byId = new Map((responses ?? []).map((r) => [r.criterionId, r.score]));
  return sections.map((s) => ({
    percentage: s.percentage,
    scores: s.criteria.map((c) => byId.get(c.criterionId)).filter((v): v is string => isScore(v)),
  }));
}

function isScore(value: string | undefined): boolean {
  return value !== undefined && /^\d+(\.\d{1,2})?$/.test(value.trim()) && Number(value) <= 5;
}

/** How many criteria still have no valid score. */
export function unscoredCount(
  sections: readonly AssessmentSection[],
  responses: readonly EvaluationResponseValue[] | undefined,
): number {
  const total = sections.reduce((n, s) => n + s.criteria.length, 0);
  const scored = scoringSections(sections, responses).reduce((n, s) => n + s.scores.length, 0);
  return total - scored;
}

export interface ScorePreview {
  overall: number;
  ratingId: number | null;
  label: string | null;
}

/**
 * The live overall and band (BR-PEV-002 to BR-PEV-004). On a saved evaluation an unchanged overall keeps
 * its saved band and label, as the server does on save (BR-PEV-008); a changed one is banded on `bands`.
 * Null while no criterion has a valid score: a blank form has no band to highlight.
 */
export function scorePreview(
  sections: readonly AssessmentSection[],
  responses: readonly EvaluationResponseValue[] | undefined,
  bands: readonly EvaluationRatingBandDto[],
  saved?: { overallScore?: number | null; ratingId?: number | null; ratingLabel?: string | null },
): ScorePreview | null {
  const scored = scoringSections(sections, responses);
  if (scored.every((s) => s.scores.length === 0)) return null;
  const overall = overallScore(scored);
  if (saved?.ratingId != null && saved.overallScore === overall) {
    return { overall, ratingId: saved.ratingId, label: saved.ratingLabel ?? null };
  }
  const band = ratingBand(overall, bands);
  return { overall, ratingId: band?.ratingId ?? null, label: band?.label ?? null };
}

interface MessageLike {
  message?: string;
}

/**
 * The scores' problem in one sentence, and the criteria it is about, from react-hook-form's error for
 * `responses`: a message on the list itself (the server's 400 `Responses` key, or "none scored"), else
 * the first row's score or note message. The per-row messages are the server's few sentences, so one
 * message above the tables says it; each bad score field is marked invalid.
 *
 * @example
 * responsesProblem({ message: "Score every criterion from 0 to 5." }, rows)
 * // → { message: "Score every criterion from 0 to 5.", invalid: Set {} }
 * responsesProblem([undefined, { score: { message: "Score every criterion from 0 to 5." } }], rows)
 * // → { message: "Score every criterion from 0 to 5.", invalid: Set { rows[1].criterionId } }
 */
export function responsesProblem(
  error: unknown,
  responses: readonly EvaluationResponseValue[],
): { message: string | null; invalid: Set<number> } {
  const invalid = new Set<number>();
  if (!error || typeof error !== "object") return { message: null, invalid };
  const list = error as MessageLike & { root?: MessageLike } & Record<number, { score?: MessageLike; comment?: MessageLike } | undefined>;
  let first: string | null = list.message ?? list.root?.message ?? null;
  responses.forEach((row, index) => {
    const item = list[index];
    if (item?.score?.message) invalid.add(row.criterionId);
    first ??= item?.score?.message ?? item?.comment?.message ?? null;
  });
  return { message: first, invalid };
}
