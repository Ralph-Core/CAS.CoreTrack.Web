import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useAcknowledgeCoaching, useInvalidateCoaching } from "@features/coaching/queries";
import { acknowledgeDefaults, acknowledgeSchema, type AcknowledgeValues } from "@features/coaching/schema";

/**
 * The coached employee's acknowledgement (BR-CCH-004): response, commitment and signature, all required. It
 * carries the `version` of the log on screen, so a supervisor edit made since the page loaded is refused (409).
 * A 409 (changed since opened, already signed, not the coached employee) toasts the server's message and reloads
 * the log; what was typed stays for a reviewed resubmit. On success the log is Completed and locked, and the
 * employee returns to My records.
 */
export function useAcknowledgeCoachingForm(id: number, version: string) {
  const navigate = useNavigate();
  const acknowledge = useAcknowledgeCoaching();
  const invalidate = useInvalidateCoaching();
  const form = useForm<AcknowledgeValues>({
    resolver: yupResolver(acknowledgeSchema),
    defaultValues: acknowledgeDefaults,
    mode: "onSubmit",
  });

  const submit = form.handleSubmit(async (values) => {
    try {
      await acknowledge.mutateAsync({ id, body: { ...values, version } });
      toast.success("Employee response submitted successfully!");
      void navigate(ROUTES.coachingMyRecords);
    } catch (error) {
      if (applyServerErrors(form, Object.keys(acknowledgeSchema.fields), error)) return;
      toast.error(apiErrorMessage(error, "Failed to submit your response. Please try again."));
      if (error instanceof ApiError && error.status === 409) void invalidate();
    }
  });

  return { form, submit, isSubmitting: acknowledge.isPending };
}
