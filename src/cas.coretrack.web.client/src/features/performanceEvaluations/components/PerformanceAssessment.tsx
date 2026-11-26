import { useId } from "react";
import type { UseFormRegister } from "react-hook-form";
import { RatingScaleCard } from "@shared/coretrack/components/RatingScaleCard";
import { AssessmentSectionTable } from "@features/performanceEvaluations/components/AssessmentSectionTable";
import {
  responsesProblem, unscoredCount, type AssessmentSection, type ScorePreview,
} from "@features/performanceEvaluations/lib/assessment";
import type { EvaluationEditValues, EvaluationResponseValue } from "@features/performanceEvaluations/schema";
import type { EvaluationRatingBandDto } from "@features/performanceEvaluations/types";

interface PerformanceAssessmentProps {
  sections: readonly AssessmentSection[];
  bands: readonly EvaluationRatingBandDto[];
  responses: readonly EvaluationResponseValue[];
  /** The overall and band to show: live while editing, saved when read-only. */
  score: ScorePreview | null;
  /** Given while editable. */
  register?: UseFormRegister<EvaluationEditValues>;
  /** react-hook-form's error for `responses`, while editable. */
  error?: unknown;
  disabled?: boolean;
}

/**
 * Performance Assessment (prototype: stacked, not a tab): the five-band rating scale with the current
 * band highlighted, each template section (Criteria | Score | Note / Remarks), and the overall. While
 * editing, the overall and band follow every keystroke; the server re-scores and stores them on save.
 */
export function PerformanceAssessment({
  sections, bands, responses, score, register, error, disabled,
}: PerformanceAssessmentProps) {
  const errorId = useId();
  const problem = register ? responsesProblem(error, responses) : { message: null, invalid: new Set<number>() };
  const missing = register ? unscoredCount(sections, responses) : 0;
  const note = register
    ? missing > 0
      ? `Preview from the scores entered so far; ${missing} ${missing === 1 ? "criterion is" : "criteria are"} not scored yet. The score is saved when you submit.`
      : "Preview. The overall is rounded once to 3 decimals and saved when you submit."
    : undefined;

  return (
    <div className="min-w-0 space-y-4">
      {/* The label is the saved one on a saved evaluation (BR-PEV-008), the live band's while editing. */}
      <RatingScaleCard
        bands={bands} activeRatingId={score?.ratingId ?? null} overall={score?.overall ?? null} label={score?.label ?? null}
        note={note}
      />
      {problem.message ? (
        <p id={errorId} role="alert" className="text-sm text-destructive">{problem.message}</p>
      ) : null}
      {sections.length === 0 ? (
        <p className="text-sm text-muted-foreground">No evaluation sections to show.</p>
      ) : (
        sections.map((section) => (
          <AssessmentSectionTable
            key={section.sectionId}
            section={section}
            responses={responses}
            register={register}
            invalid={problem.invalid}
            errorId={errorId}
            disabled={disabled}
          />
        ))
      )}
    </div>
  );
}
