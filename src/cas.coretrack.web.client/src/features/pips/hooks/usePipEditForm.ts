import { useMemo } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { issueFieldNames, issuesFromDetail, remapIssueErrors, toIssueRequests } from "@features/pips/lib/issues";
import { pipPath } from "@features/pips/lib/pipRules";
import { pipQueries, useInvalidatePips, usePipManagers } from "@features/pips/queries";
import { pipEditSchema, type PipEditValues } from "@features/pips/schema";
import type { PipDetailDto } from "@features/pips/types";

const FIELDS = Object.keys(pipEditSchema.fields);

/** The edit form's starting values: the PIP as saved. */
function valuesFrom(record: PipDetailDto): PipEditValues {
  return {
    l1ManagerId: record.l1ManagerId ?? 0,
    l2ManagerId: record.l2ManagerId ?? 0,
    periodStart: record.periodStart ?? "",
    periodEnd: record.periodEnd ?? "",
    durationStart: record.durationStart ?? "",
    durationEnd: record.durationEnd ?? "",
    firstMonthEndReview: record.firstMonthEndReview ?? "",
    secondMonthEndReview: record.secondMonthEndReview ?? "",
    issues: issuesFromDetail(record.issues),
  };
}

/**
 * The edit page (BR-SIG-002, ruling R9): managers, period (the review length is recomputed by the server),
 * duration, month reviews and the issue set (replaced), while the employee has not signed the PIP. Employee,
 * department and the supervisor's signature never change. A 409 (signed or changed meanwhile) or a 404 shows the
 * server's message and reloads the PIP; a 400 lands on its field or card.
 */
export function usePipEditForm(record: PipDetailDto, maxIssues: number) {
  const navigate = useNavigate();
  const update = pipQueries.useUpdate();
  const invalidate = useInvalidatePips();
  const managers = usePipManagers();
  const values = useMemo(() => valuesFrom(record), [record]);
  const form = useForm<PipEditValues>({ resolver: yupResolver(pipEditSchema), values, mode: "onSubmit" });

  const save = form.handleSubmit(async (edited) => {
    try {
      await update.mutateAsync({
        id: record.id,
        payload: {
          l1ManagerId: edited.l1ManagerId,
          l2ManagerId: edited.l2ManagerId,
          periodStart: edited.periodStart,
          periodEnd: edited.periodEnd,
          durationStart: edited.durationStart,
          durationEnd: edited.durationEnd,
          firstMonthEndReview: edited.firstMonthEndReview,
          secondMonthEndReview: edited.secondMonthEndReview || null,
          issues: toIssueRequests(edited.issues),
        },
      });
      toast.success("PIP updated successfully.");
      void navigate(pipPath(record.id));
    } catch (error) {
      if (applyServerErrors(form, [...FIELDS, ...issueFieldNames(edited.issues)], remapIssueErrors(error))) return;
      toast.error(apiErrorMessage(error, "Failed to update the PIP. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
    }
  });

  return { form, content: form, managers, maxIssues, save, isSaving: update.isPending };
}
