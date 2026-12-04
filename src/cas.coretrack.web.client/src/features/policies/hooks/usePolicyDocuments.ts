import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError, type FileDownload } from "@shared/api/httpClient";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { policiesApi } from "@features/policies/api";
import { policyQueries, useInvalidatePolicies } from "@features/policies/queries";

/** A copy to preview or download: the document, and optionally one employee's acknowledged copy. */
export interface PolicyFileTarget {
  id: number;
  documentName: string;
  /** Set for a manager's view / download of that employee's copy; omitted = GET /preview (or my own download). */
  employeeId?: number;
  employeeName?: string | null;
  /** Download only: my own copy (GET /download with no employee id). */
  own?: boolean;
}

const isStale = (error: unknown) => error instanceof ApiError && (error.status === 409 || error.status === 404);

function fetchFile(target: PolicyFileTarget): Promise<FileDownload> {
  if (target.employeeId) return policiesApi.download(target.id, target.employeeId);
  return target.own ? policiesApi.download(target.id) : policiesApi.preview(target.id);
}

/**
 * Saves a stamped copy (ruling R7) as a Blob through the authenticated client, under the server's name. With a
 * `file` already fetched for the viewer, saves that instead of asking again. Resolves after toasting, never rejects;
 * a 409/404 refreshes the policies data.
 */
export function usePolicyDownload() {
  const invalidate = useInvalidatePolicies();
  return async (target: PolicyFileTarget, file?: FileDownload) => {
    const toastId = toast.loading(target.employeeName ? `Downloading ${target.employeeName}'s document...` : "Downloading the document...");
    try {
      const { blob, fileName } = file ?? (await fetchFile(target));
      saveBlob(blob, fileName ?? `${target.documentName}.docx`);
      toast.success("Document downloaded successfully!", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download document. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
      if (isStale(error)) void invalidate();
    }
  };
}

/** The preview dialog's target; `null` = closed. */
export function usePolicyPreview() {
  const [target, setTarget] = useState<PolicyFileTarget | null>(null);
  return { target, open: setTarget, close: () => setTarget(null) };
}

/**
 * Deleting a document (ruling R8, asked first: BR-SIG-004). `deleteFromRow` throws on failure (RowActionsMenu toasts
 * the server's message) after refetching on a 409/404; `deleteFromSummary` leaves the summary first, so the deleted
 * document's page never flashes "not found".
 */
export function usePolicyDelete() {
  const remove = policyQueries.useRemove();
  const invalidate = useInvalidatePolicies();
  const navigate = useNavigate();
  const [confirming, setConfirming] = useState(false);
  const [leaving, setLeaving] = useState(false);

  async function deleteFromRow(id: number) {
    try {
      await remove.mutateAsync(id);
      toast.success("Policy document removed successfully!");
    } catch (error) {
      if (isStale(error)) void invalidate();
      throw error;
    }
  }

  async function deleteFromSummary(id: number) {
    setLeaving(true);
    try {
      await policiesApi.remove(id);
      toast.success("Policy document removed successfully!");
      void navigate(ROUTES.policies);
      void invalidate();
    } catch (error) {
      toast.error(apiErrorMessage(error, "Failed to delete document. Please try again."));
      if (isStale(error)) void invalidate();
    } finally {
      setLeaving(false);
      setConfirming(false);
    }
  }

  return {
    deleteFromRow, deleteFromSummary, isDeleting: remove.isPending || leaving,
    confirming, askToDelete: () => setConfirming(true), cancelDelete: () => !leaving && setConfirming(false),
  };
}

