import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useAcknowledgeEvaluation, useInvalidateEvaluations } from "@features/performanceEvaluations/queries";

/**
 * The employee's acknowledgement (BR-PEV-005): the signature alone, submitted the moment it is drawn
 * or picked in the signature dialog; no comments and no separate Submit. It carries the `version` of
 * the evaluation on screen, so a supervisor edit made since the page loaded is refused (409, SEC M4).
 * On success the evaluation is Completed (the signed email goes out on the server, best effort) and
 * the employee returns to My records. A 409 (changed since opened, already signed, not the subject)
 * toasts the server's message, reloads the evaluation and closes the dialog, so the employee reviews
 * what is now on screen before signing again. Any other failure rejects: the dialog stays open and
 * toasts the message (400 signature rules).
 */
export function useAcknowledgeSignature(id: number, version: string) {
  const navigate = useNavigate();
  const acknowledge = useAcknowledgeEvaluation();
  const invalidate = useInvalidateEvaluations();

  async function sign(signature: string): Promise<void> {
    try {
      await acknowledge.mutateAsync({ id, body: { signature, version } });
    } catch (error) {
      if (!(error instanceof ApiError && error.status === 409)) throw error;
      toast.error(apiErrorMessage(error, "This evaluation changed. Reload and review it before signing."));
      void invalidate();
      return;
    }
    toast.success("Performance evaluation acknowledged.");
    void navigate(ROUTES.performanceEvaluationMyRecords);
  }

  return { sign, isSigning: acknowledge.isPending };
}
