import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { scorecardQueries, useAcknowledgeScorecard } from "@features/scorecards/queries";
import { acknowledgeDefaults, acknowledgeSchema, type AcknowledgeValues } from "@features/scorecards/schema";

/**
 * The employee's acknowledgement (BR-SCR-004): comments or commitments and a signature, both
 * required. On success the scorecard is Completed and the signed email goes out (best effort, on
 * the server); the employee returns to My records. A 409 (already signed, or not the subject)
 * shows the server's message and reloads the record.
 */
export function useAcknowledgeForm(id: number) {
  const navigate = useNavigate();
  const client = useQueryClient();
  const acknowledge = useAcknowledgeScorecard();
  const form = useForm<AcknowledgeValues>({
    resolver: yupResolver(acknowledgeSchema),
    defaultValues: acknowledgeDefaults,
    mode: "onSubmit",
  });

  const submit = form.handleSubmit(async (values) => {
    try {
      await acknowledge.mutateAsync({ id, body: { agentComments: values.agentComments, signature: values.signature } });
      toast.success("Scorecard acknowledged.");
      void navigate(ROUTES.scorecardMyRecords);
    } catch (error) {
      if (applyServerErrors(form, Object.keys(acknowledgeSchema.fields), error)) return;
      toast.error(apiErrorMessage(error, "Failed to submit acknowledgement. Please try again."));
      if (error instanceof ApiError && error.status === 409) {
        void client.invalidateQueries({ queryKey: scorecardQueries.keys.all });
      }
    }
  });

  return { form, submit, isSubmitting: acknowledge.isPending };
}
