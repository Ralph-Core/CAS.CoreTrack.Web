import { useId } from "react";
import type { UseFormRegister } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Textarea } from "@shared/components/ui/textarea";
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";
import { cn } from "@shared/lib/cn";
import { formatScore, sectionRatingText } from "@shared/coretrack/lib/scoring";
import { scoringSections, type AssessmentSection } from "@features/performanceEvaluations/lib/assessment";
import { NOTE_MAX_LENGTH, type EvaluationEditValues, type EvaluationResponseValue } from "@features/performanceEvaluations/schema";

interface AssessmentSectionTableProps {
  section: AssessmentSection;
  /** The form's criterion rows (live values while editing, saved values when read-only). */
  responses: readonly EvaluationResponseValue[];
  /** Given while editable: the score and note fields register on the form's `responses`. */
  register?: UseFormRegister<EvaluationEditValues>;
  /** Criterion ids whose score is invalid (shown with aria-invalid; the message is above the tables). */
  invalid?: ReadonlySet<number>;
  /** id of the message the invalid scores point to. */
  errorId?: string;
  disabled?: boolean;
}

/**
 * One template section (old PerformanceSection.jsx): "{Title} ({weight}%)", its description, then
 * Criteria | Score | Note / Remarks and a closing Section Rating row. Editable rows register on the
 * form; read-only rows show the saved score and note. The Section Rating is the live weighted
 * contribution while editing, else the saved one (BR-PEV-002), to 3 decimals.
 */
export function AssessmentSectionTable({
  section, responses, register, invalid, errorId, disabled = false,
}: AssessmentSectionTableProps) {
  const titleId = useId();
  const indexOf = (criterionId: number) => responses.findIndex((r) => r.criterionId === criterionId);
  const rating = register || section.savedRating === undefined
    ? sectionRatingText(scoringSections([section], responses)[0].scores, section.percentage)
    : formatScore(section.savedRating);

  return (
    <section aria-labelledby={titleId} className="min-w-0 space-y-2 rounded-xl border border-border p-3 sm:p-4">
      <h3 id={titleId} className="text-sm font-semibold">
        {/* Up to 2 decimals, trailing zeros trimmed: 30 → "30%", 33.33 → "33.33%", 33.5 → "33.5%". */}
        {section.title} ({formatScore(section.percentage, 2).replace(/\.?0+$/, "")}%)
      </h3>
      {section.description ? <p className="text-sm text-muted-foreground">{section.description}</p> : null}
      <Table className="min-w-[34rem] table-fixed">
        <TableHeader>
          <TableRow>
            <TableHead className="w-5/12">Criteria</TableHead>
            <TableHead className="w-24 text-center">Score</TableHead>
            <TableHead>Note / Remarks</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {section.criteria.map((criterion) => {
            const index = indexOf(criterion.criterionId);
            const row = responses[index];
            const bad = invalid?.has(criterion.criterionId) ?? false;
            return (
              <TableRow key={criterion.criterionId} className="align-top">
                <TableCell className="whitespace-normal">
                  <p className="font-medium break-words">{criterion.name}</p>
                  {criterion.description ? <p className="text-xs text-muted-foreground">{criterion.description}</p> : null}
                </TableCell>
                <TableCell className="text-center">
                  {register && index >= 0 ? (
                    <Input
                      type="number" inputMode="decimal" min={0} max={5} step={0.01}
                      className={cn("mx-auto w-20 text-center", bad && "border-destructive")}
                      aria-label={`Score for ${criterion.name}`} aria-required aria-invalid={bad || undefined}
                      aria-describedby={bad ? errorId : undefined} disabled={disabled}
                      {...register(`responses.${index}.score`)}
                    />
                  ) : (
                    <span className="tabular-nums">{row?.score || "—"}</span>
                  )}
                </TableCell>
                <TableCell className="whitespace-normal">
                  {register && index >= 0 ? (
                    <Textarea
                      rows={2} maxLength={NOTE_MAX_LENGTH} placeholder="Enter notes or remarks..."
                      aria-label={`Note or remarks for ${criterion.name}`} disabled={disabled}
                      {...register(`responses.${index}.comment`)}
                    />
                  ) : (
                    <p className="text-sm whitespace-pre-wrap break-words">{row?.comment?.trim() ? row.comment : "—"}</p>
                  )}
                </TableCell>
              </TableRow>
            );
          })}
          <TableRow className="bg-muted/50 font-medium">
            <TableCell>Section Rating</TableCell>
            <TableCell className="text-center tabular-nums">{rating}</TableCell>
            <TableCell />
          </TableRow>
        </TableBody>
      </Table>
    </section>
  );
}
