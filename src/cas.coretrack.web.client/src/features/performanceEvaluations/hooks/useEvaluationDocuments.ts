import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { performanceEvaluationsApi } from "@features/performanceEvaluations/api";
import { emailSentMessage } from "@features/performanceEvaluations/lib/evaluationRules";
import { useEmailEvaluation, useInvalidateEvaluations } from "@features/performanceEvaluations/queries";

interface DocumentTarget {
  id: number;
  status: string;
  employeeName?: string | null;
}

/**
 * The evaluation's two document actions, shared by the row menu and the detail page:
 * - download: GET /{id}/pdf as a Blob through the authenticated client (preview header included),
 *   saved under the server's file name; HR may download an SFR3 evaluation it can see;
 * - email: POST /{id}/email, whose meaning depends on the status (Pending: to the employee to sign;
 *   Completed: the signed PDF again). A 409 (e.g. no company email, view-only reach) shows the
 *   server's message and refreshes the evaluation data.
 * Both resolve after toasting; neither rejects.
 */
export function useEvaluationDocuments() {
  const invalidate = useInvalidateEvaluations();
  const sendEmail = useEmailEvaluation();

  function refetchOnConflict(error: unknown) {
    if (error instanceof ApiError && error.status === 409) void invalidate();
  }

  async function download(target: DocumentTarget) {
    const name = target.employeeName || "employee";
    const toastId = toast.loading(`Downloading ${name}'s evaluation...`);
    try {
      const { blob, fileName } = await performanceEvaluationsApi.downloadPdf(target.id);
      saveBlob(blob, fileName ?? `${name} - Performance Evaluation.pdf`);
      toast.success("Evaluation downloaded successfully!", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download evaluation. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
    }
  }

  async function email(target: DocumentTarget) {
    try {
      await sendEmail.mutateAsync(target.id);
      toast.success(emailSentMessage(target.status));
    } catch (error) {
      toast.error(apiErrorMessage(error, "Failed to send the evaluation."));
      refetchOnConflict(error);
    }
  }

  return { download, email, isEmailing: sendEmail.isPending, refetchOnConflict };
}
