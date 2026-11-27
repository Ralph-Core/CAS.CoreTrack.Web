import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { Skeleton } from "@shared/components/ui/skeleton";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { LoadError } from "@features/scorecards/components/LoadError";
import { CheckInFields } from "@features/pips/components/CheckInFields";
import { useCheckInForm } from "@features/pips/hooks/useCheckInForm";
import { isInsideToaster } from "@features/pips/lib/checkIn";
import type { CheckInDialogState, CheckInTarget } from "@features/pips/hooks/useCheckInDialog";

/**
 * "Create Weekly Check-in Log" / "Edit Weekly Check-in Log" (old WeeklyCheckinLogModal.jsx). Mounted per opening,
 * so every opening starts from the check-in as saved (or empty).
 */
export function CheckInDialog({ dialog }: { dialog: CheckInDialogState }) {
  const { target } = dialog;
  if (!target) return null;
  return <CheckInDialogBody key={`${target.pipId}-${target.checkIn?.checkInId ?? "new"}`} target={target} close={dialog.close} />;
}

/**
 * The discard guard (old modal `requestClose`): X, Esc and a click outside all go through `requestClose`, which
 * asks before throwing away unsaved work (create: any date, the signature or a note; edit: anything changed);
 * an outside click never closes the modal on its own, and a click on a toast (Sonner renders outside the dialog)
 * does nothing at all. A successful save closes it without asking.
 */
function CheckInDialogBody({ target, close }: { target: CheckInTarget; close: () => void }) {
  const checkIn = useCheckInForm(target, close);
  const { editing, pipForm, ready, isSaving } = checkIn;
  const title = editing ? "Edit Weekly Check-in Log" : "Create Weekly Check-in Log";

  return (
    <>
      <Dialog open onOpenChange={(open) => !open && checkIn.requestClose()}>
        <DialogContent
          className="max-h-[90dvh] overflow-y-auto sm:max-w-3xl"
          onEscapeKeyDown={(event) => { event.preventDefault(); checkIn.requestClose(); }}
          onInteractOutside={(event) => {
            event.preventDefault();
            if (isInsideToaster(event.target)) return; // FR M4: dismissing a toast is not leaving the modal
            checkIn.requestClose();
          }}
        >
          <DialogHeader>
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>
              {editing
                ? "Change the dates or notes of this check-in. It can be edited until the employee signs it."
                : "Record this week's check-in: the period, a note on every review objective, and your signature."}
            </DialogDescription>
          </DialogHeader>
          {ready ? (
            <form id="pip-check-in-form" noValidate onSubmit={(event) => void checkIn.submit(event)} aria-label={title}>
              <CheckInFields target={target} checkIn={checkIn} />
            </form>
          ) : pipForm.isError ? (
            <LoadError error={pipForm.error} what="the review objectives" onRetry={() => void pipForm.refetch()} />
          ) : (
            <div className="space-y-3" aria-busy="true" aria-label="Loading the review objectives">
              <Skeleton className="h-24 w-full" />
              <Skeleton className="h-48 w-full" />
            </div>
          )}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={checkIn.requestClose} disabled={isSaving}>Cancel</Button>
            <Button type="submit" form="pip-check-in-form" disabled={!ready || isSaving}>
              {isSaving ? "Saving..." : "Save Check-in Log"}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
      <ConfirmDialog
        open={checkIn.confirmingDiscard}
        title="Discard unsaved changes?"
        description={editing ? "Your changes to this check-in will be lost." : "The check-in you started will be lost."}
        confirmLabel="Discard"
        onConfirm={checkIn.discard}
        onCancel={checkIn.keepEditing}
      />
    </>
  );
}
