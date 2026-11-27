import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useAcknowledgeCheckIn, useAcknowledgePip, useDeleteCheckIn, useInvalidatePips } from "@features/pips/queries";
import type { PipCheckInDto, PipDetailDto } from "@features/pips/types";

/** A refusal the page answers by reloading: changed since read, already signed, not allowed, or gone. */
const isConflict = (error: unknown) => error instanceof ApiError && (error.status === 409 || error.status === 404);

/**
 * The employee's signatures on the acknowledgement page, through the shared SignatureDialog (its `onSign`):
 * - `signPip`: POST /{id}/acknowledge with the PIP version on screen (ruling R10);
 * - `signCheckIn`: POST /{id}/check-ins/{checkInId}/acknowledge with THAT check-in's version (BR-PIP-005).
 * Both refetch the PIP afterwards (a signature moves the PIP's version and may complete it, BR-PIP-004). A 409/404
 * (changed since read, already signed) toasts the server's message, reloads the PIP and closes the dialog so the
 * employee reviews what changed; any other failure rejects, so the dialog stays open and shows it.
 */
export function usePipSigning(record: PipDetailDto) {
  const signPipMutation = useAcknowledgePip();
  const signCheckInMutation = useAcknowledgeCheckIn();
  const invalidate = useInvalidatePips();

  async function run(action: () => Promise<void>, success: string) {
    try {
      await action();
      toast.success(success);
    } catch (error) {
      if (!isConflict(error)) throw error;
      toast.error(apiErrorMessage(error, "This PIP changed. It has been reloaded; review it and sign again."));
      void invalidate();
    }
  }

  const signPip = (signature: string) =>
    run(() => signPipMutation.mutateAsync({ id: record.id, body: { signature, version: record.version } }), "PIP signed successfully!");

  const signCheckIn = (checkIn: PipCheckInDto, signature: string) =>
    run(
      () => signCheckInMutation.mutateAsync({ id: record.id, checkInId: checkIn.checkInId, body: { signature, version: checkIn.version } }),
      "Weekly check-in signed successfully!",
    );

  return { signPip, signCheckIn };
}

/** Deletes a check-in (BR-PIP-008); resolves after toasting, so the confirm dialog always closes. */
export function useDeleteCheckInAction(pipId: number) {
  const remove = useDeleteCheckIn();
  const invalidate = useInvalidatePips();
  return {
    isDeleting: remove.isPending,
    async run(checkIn: PipCheckInDto) {
      try {
        await remove.mutateAsync({ id: pipId, checkInId: checkIn.checkInId });
        toast.success("Weekly check-in deleted successfully.");
      } catch (error) {
        toast.error(apiErrorMessage(error, "Failed to delete the weekly check-in. Please try again."));
        if (isConflict(error)) void invalidate();
      }
    },
  };
}
