import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { ovrApi } from "@features/violationReports/api";
import { ovrQueries, useInvalidateOvrs, useSupervisorSignOvr } from "@features/violationReports/queries";

/** The report a download or delete is for (a table row or the detail record). */
export interface OvrTarget {
  id: number;
  employeeName?: string | null;
}

const isConflict = (error: unknown) => error instanceof ApiError && (error.status === 409 || error.status === 404);

/**
 * GET /{id}/pdf (the report as saved, BR-OVR-005) as a Blob through the authenticated client, saved under the
 * server's file name. Resolves after toasting and never rejects; a 404 refreshes the OVR data.
 */
export function useOvrPdf() {
  const invalidate = useInvalidateOvrs();
  return async (target: OvrTarget) => {
    const name = target.employeeName || "employee";
    const toastId = toast.loading(`Downloading ${name}'s violation report...`);
    try {
      const { blob, fileName } = await ovrApi.downloadPdf(target.id);
      saveBlob(blob, fileName ?? `OVR-${target.id}.pdf`);
      toast.success("Violation report downloaded successfully!", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download the violation report. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
      if (error instanceof ApiError && error.status === 404) void invalidate();
    }
  };
}

/**
 * Deleting a report (BR-OVR-007, asked first: BR-SIG-004). `deleteOvr` throws on failure (RowActionsMenu toasts the
 * server's message) after refetching on a 409/404. The detail page's `confirming` state drives its own dialog and
 * returns to the dashboard on success.
 */
export function useOvrDelete() {
  const remove = ovrQueries.useRemove();
  const invalidate = useInvalidateOvrs();
  const navigate = useNavigate();
  const [confirming, setConfirming] = useState(false);
  const [leaving, setLeaving] = useState(false);

  async function deleteOvr(target: OvrTarget) {
    try {
      await remove.mutateAsync(target.id);
      toast.success("Violation report deleted successfully.");
    } catch (error) {
      if (isConflict(error)) void invalidate();
      throw error;
    }
  }

  /** Leaves the page before the OVR keys refetch, so the deleted report's own page never flashes "not found". */
  async function deleteFromDetail(target: OvrTarget) {
    setLeaving(true);
    try {
      await ovrApi.remove(target.id);
      toast.success("Violation report deleted successfully.");
      void navigate(ROUTES.violationReports);
      void invalidate();
    } catch (error) {
      toast.error(apiErrorMessage(error, "Failed to delete the violation report. Please try again."));
      if (isConflict(error)) void invalidate();
    } finally {
      setLeaving(false);
      setConfirming(false);
    }
  }

  return {
    deleteOvr, deleteFromDetail, isDeleting: remove.isPending || leaving,
    confirming, askToDelete: () => setConfirming(true), cancelDelete: () => !leaving && setConfirming(false),
  };
}

/**
 * "Sign as Supervisor" (BR-OVR-004, rulings R10 / R12), through the shared SignatureDialog's `onSign`. A 409/404
 * (already signed, not allowed, gone) toasts the server's message, reloads the report and closes the dialog; any
 * other failure rejects, so the dialog stays open and shows it.
 */
export function useOvrSupervisorSign(id: number) {
  const mutation = useSupervisorSignOvr();
  const invalidate = useInvalidateOvrs();
  return async (signature: string) => {
    try {
      await mutation.mutateAsync({ id, signature });
      toast.success("Supervisor signature added successfully!");
    } catch (error) {
      if (!isConflict(error)) throw error;
      toast.error(apiErrorMessage(error, "This report changed. It has been reloaded; review it and sign again."));
      void invalidate();
    }
  };
}
