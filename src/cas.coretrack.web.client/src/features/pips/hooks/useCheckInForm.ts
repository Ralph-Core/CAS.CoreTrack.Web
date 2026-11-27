import { useMemo, useState } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import {
  checkInFieldNames, checkInValuesFrom, hasUnsavedWork, newCheckInValues, remapNoteErrors, toCreateCheckInRequest,
  toUpdateCheckInRequest, type CheckInValues,
} from "@features/pips/lib/checkIn";
import { useInvalidatePips, usePipForm, useSaveCheckIn } from "@features/pips/queries";
import { checkInCreateSchema, checkInEditSchema } from "@features/pips/schema";
import type { CheckInTarget } from "@features/pips/hooks/useCheckInDialog";

/**
 * The Weekly Check-in modal's form (ruling R11). Create: empty dates, one empty note per ACTIVE review objective
 * (GET /form) and the Manager / Team Leader signature. Edit: the check-in as recorded (its own objectives; the
 * signature is not asked again). Saving answers the whole PIP, which seeds the detail; every PIP key is then
 * refetched, since the PIP's version moved (R2). A 400 lands on its date or note card; a 409/404 shows the
 * server's message and reloads the PIP; a 404 also closes the modal (nothing left to save to), a 409 keeps it open.
 *
 * `requestClose` is the discard guard: with unsaved work it asks first (`confirmingDiscard`), otherwise it closes.
 * A successful save closes without asking.
 */
export function useCheckInForm(target: CheckInTarget, close: () => void) {
  const editing = target.checkIn !== undefined;
  const pipForm = usePipForm();
  const save = useSaveCheckIn();
  const invalidate = useInvalidatePips();
  const [confirmingDiscard, setConfirmingDiscard] = useState(false);

  const objectives = pipForm.data?.reviewObjectives;
  const baseline = useMemo<CheckInValues | undefined>(() => {
    if (target.checkIn) return checkInValuesFrom(target.checkIn);
    return objectives ? newCheckInValues(objectives) : undefined;
  }, [target.checkIn, objectives]);

  const form = useForm<CheckInValues>({
    resolver: yupResolver(editing ? checkInEditSchema : checkInCreateSchema),
    values: baseline,
    resetOptions: { keepDirtyValues: true }, // a refetched form list never wipes what was typed
    mode: "onSubmit",
  });

  function requestClose() {
    if (save.isPending) return;
    if (baseline && hasUnsavedWork(form.getValues(), editing ? baseline : null)) setConfirmingDiscard(true);
    else close();
  }

  const submit = form.handleSubmit(async (values) => {
    try {
      await save.mutateAsync(
        target.checkIn
          ? { id: target.pipId, checkInId: target.checkIn.checkInId, body: toUpdateCheckInRequest(values) }
          : { id: target.pipId, body: toCreateCheckInRequest(values) },
      );
      toast.success(editing ? "Weekly check-in updated successfully." : "Weekly check-in saved successfully!");
      close();
    } catch (error) {
      if (applyServerErrors(form, checkInFieldNames(values.notes), remapNoteErrors(error, values.notes))) return;
      toast.error(apiErrorMessage(error, "Failed to save the weekly check-in. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
      // FR M5: a 404 means the PIP or this check-in is gone (or out of reach), so there is nothing left to save to:
      // close without the discard guard. A 409 keeps the modal open so the work can be retried or copied.
      if (error instanceof ApiError && error.status === 404) close();
    }
  });

  return {
    form, editing, pipForm, ready: baseline !== undefined, objectives: baseline?.notes ?? [], submit, isSaving: save.isPending,
    requestClose, confirmingDiscard, keepEditing: () => setConfirmingDiscard(false), discard: close,
  };
}

export type CheckInForm = ReturnType<typeof useCheckInForm>;
