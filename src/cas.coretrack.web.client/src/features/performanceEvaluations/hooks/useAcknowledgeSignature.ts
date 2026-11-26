import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { useAcknowledgeEvaluation, useInvalidateEvaluations } from "@features/performanceEvaluations/queries";

/**
 * The employee's acknowledgement (BR-PEV-005): the signature alone, submitted the moment it is drawn
 * or picked in the signature dialog; no comments and no separate Submit. On success the evaluation is
 * Completed (the signed email goes out on the server, best effort) and the employee returns to My
 * records. A failure rejects, so the dialog stays open and toasts the server's message (400 signature
 * rules, 409 already signed or not the subject); a 409 also reloads the evaluation.
 */
export function useAcknowledgeSignature(id: number) {
  const navigate = useNavigate();
  const acknowledge = useAcknowledgeEvaluation();
  const invalidate = useInvalidateEvaluations();

  async function sign(signature: string): Promise<void> {
    try {
      await acknowledge.mutateAsync({ id, body: { signature } });
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) void invalidate();
      throw error;
    }
    toast.success("Performance evaluation acknowledged.");
    void navigate(ROUTES.performanceEvaluationMyRecords);
  }

  return { sign, isSigning: acknowledge.isPending };
}
