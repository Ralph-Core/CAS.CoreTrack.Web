import { useMemo } from "react";
import { useForm, useWatch } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import {
  editValuesFrom, scorePreview, sectionsFromDetail, toScoreRequests,
} from "@features/performanceEvaluations/lib/assessment";
import { evaluationQueries, useInvalidateEvaluations } from "@features/performanceEvaluations/queries";
import { evaluationEditSchema, type EvaluationEditValues } from "@features/performanceEvaluations/schema";
import type { EvaluationDetailDto } from "@features/performanceEvaluations/types";

const FIELDS = Object.keys(evaluationEditSchema.fields);

/**
 * The detail page's edit (BR-SIG-002: until the employee signs): the scores and notes, and the
 * Developmental Action Plan, as the old View page. The evaluation date and period are sent back as
 * saved. The form follows the record: after a save (or a refetch) it resets to the server's values, so
 * the "Update Scorecard" bar shows only while something is changed. The live preview re-scores the
 * SAVED weights (BR-PEV-008); an unchanged overall keeps its saved band. A 409 (signed meanwhile, a
 * concurrent change, view-only reach) or a 404 shows the server's message and reloads the evaluation.
 */
export function useEvaluationEditForm(record: EvaluationDetailDto) {
  const update = evaluationQueries.useUpdate();
  const invalidate = useInvalidateEvaluations();
  const values = useMemo(() => editValuesFrom(record), [record]);
  const sections = useMemo(() => sectionsFromDetail(record), [record]);
  const form = useForm<EvaluationEditValues>({
    resolver: yupResolver(evaluationEditSchema),
    values,
    mode: "onSubmit",
  });
  const responses = useWatch({ control: form.control, name: "responses" });
  const score = scorePreview(sections, responses, record.ratingBands, record);

  const save = form.handleSubmit(async (edited) => {
    try {
      await update.mutateAsync({
        id: record.id,
        payload: {
          evaluationDate: record.evaluationDate,
          periodStartDate: record.periodStartDate,
          periodEndDate: record.periodEndDate,
          responses: toScoreRequests(edited.responses),
          strengths: edited.strengths,
          areasForImprovement: edited.areasForImprovement,
          additionalRemarks: edited.additionalRemarks || null,
        },
      });
      toast.success("Performance evaluation updated successfully.");
    } catch (error) {
      if (applyServerErrors(form, FIELDS, error)) return;
      toast.error(apiErrorMessage(error, "Failed to update the evaluation. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
    }
  });

  return {
    form, sections, responses, score, save,
    cancel: () => form.reset(values),
    isDirty: form.formState.isDirty,
    isSaving: update.isPending,
  };
}

export type EvaluationEdit = ReturnType<typeof useEvaluationEditForm>;
