import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { pipsApi } from "@features/pips/api";
import { pipQueries, useInvalidatePips } from "@features/pips/queries";

/** The PIP a download or delete is for (a table row or the detail record). */
export interface PipTarget {
  id: number;
  employeeName?: string | null;
}

/**
 * GET /{id}/pdf (ruling R14: the PIP then each live check-in, one document) as a Blob through the authenticated
 * client, saved under the server's file name. Resolves after toasting and never rejects; a 404 refreshes the
 * PIP data.
 */
export function usePipPdf() {
  const invalidate = useInvalidatePips();
  return async (target: PipTarget) => {
    const name = target.employeeName || "employee";
    const toastId = toast.loading(`Downloading ${name}'s PIP document...`);
    try {
      const { blob, fileName } = await pipsApi.downloadPdf(target.id);
      saveBlob(blob, fileName ?? `PIP-${target.id}.pdf`);
      toast.success("PIP document downloaded successfully!", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download the PIP document. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
      if (error instanceof ApiError && error.status === 404) void invalidate();
    }
  };
}

/**
 * Deleting a PIP (BR-PIP-008, asked first: BR-SIG-004). `remove` throws on failure (RowActionsMenu toasts the
 * server's message) after refetching on a 409/404. The detail page's `confirmDelete` state drives its own dialog
 * and returns to the dashboard on success.
 */
export function usePipDelete() {
  const remove = pipQueries.useRemove();
  const invalidate = useInvalidatePips();
  const navigate = useNavigate();
  const [confirming, setConfirming] = useState(false);
  const [leaving, setLeaving] = useState(false);

  async function deletePip(target: PipTarget) {
    try {
      await remove.mutateAsync(target.id);
      toast.success("PIP record deleted successfully.");
    } catch (error) {
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
      throw error;
    }
  }

  /** Leaves the page before the PIP keys refetch, so the deleted PIP's own page never flashes "not found". */
  async function deleteFromDetail(target: PipTarget) {
    setLeaving(true);
    try {
      await pipsApi.remove(target.id);
      toast.success("PIP record deleted successfully.");
      void navigate(ROUTES.pips);
      void invalidate();
    } catch (error) {
      toast.error(apiErrorMessage(error, "Failed to delete the PIP. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
    } finally {
      setLeaving(false);
      setConfirming(false);
    }
  }

  return {
    deletePip, deleteFromDetail, isDeleting: remove.isPending || leaving,
    confirming, askToDelete: () => setConfirming(true), cancelDelete: () => !leaving && setConfirming(false),
  };
}
