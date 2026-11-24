import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { scorecardsApi } from "@features/scorecards/api";
import { emailSentMessage } from "@features/scorecards/lib/scorecardRules";
import { scorecardQueries, useEmailScorecard } from "@features/scorecards/queries";

interface DocumentTarget {
  id: number;
  status: string;
  employeeName?: string | null;
}

/**
 * The scorecard's two document actions, shared by the row menu and the detail page:
 * - download: GET /{id}/pdf as a Blob through the authenticated client (preview header included),
 *   saved under the server's file name;
 * - email: POST /{id}/email, whose meaning depends on the status (Pending: to the employee to sign;
 *   Completed: the signed PDF again). A 409 (e.g. no company email on record) shows the server's
 *   message and refreshes the scorecard data.
 * Both resolve after toasting; neither rejects, so a caller has nothing to catch.
 */
export function useScorecardDocuments() {
  const client = useQueryClient();
  const sendEmail = useEmailScorecard();

  function refetchOnConflict(error: unknown) {
    if (error instanceof ApiError && error.status === 409) void client.invalidateQueries({ queryKey: scorecardQueries.keys.all });
  }

  async function download(target: DocumentTarget) {
    const name = target.employeeName || "employee";
    const toastId = toast.loading(`Downloading ${name}'s scorecard...`);
    try {
      const { blob, fileName } = await scorecardsApi.downloadPdf(target.id);
      saveBlob(blob, fileName ?? `${name} - Scorecard.pdf`);
      toast.success("Scorecard downloaded successfully!", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download scorecard. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
    }
  }

  async function email(target: DocumentTarget) {
    try {
      await sendEmail.mutateAsync(target.id);
      toast.success(emailSentMessage(target.status));
    } catch (error) {
      toast.error(apiErrorMessage(error, "Failed to send scorecard."));
      refetchOnConflict(error);
    }
  }

  return { download, email, isEmailing: sendEmail.isPending, refetchOnConflict };
}
