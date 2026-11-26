import { useMemo } from "react";
import { useForm, useWatch, type UseFormReturn } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { checklistFieldNames, itemsFromDetail, remapTickErrors, toTicks } from "@features/coaching/lib/checklist";
import { coachingPath } from "@features/coaching/lib/coachingRules";
import { coachingQueries, useInvalidateCoaching } from "@features/coaching/queries";
import { coachingEditSchema, type CoachingContentValues, type CoachingEditValues } from "@features/coaching/schema";
import type { CoachingDetailDto } from "@features/coaching/types";

/**
 * The fields a 400 can land on. `removedAttachmentIds` and `existingCount` have no visible field, so a
 * `RemovedAttachmentIds` error is left unmapped: `applyServerErrors` toasts it instead of setting a hidden error.
 */
const FIELDS = Object.keys(coachingEditSchema.fields).filter((name) => name !== "removedAttachmentIds" && name !== "existingCount");

/** True for the server's 400 on a removed id that is no longer a live attachment of the log (another edit got there first). */
const isStaleRemoval = (error: unknown) => error instanceof ApiError && error.errors?.RemovedAttachmentIds !== undefined;

/** The edit form's starting values: the log as saved, its retired-but-recorded ticks included (ruling R8). */
function valuesFrom(record: CoachingDetailDto): CoachingEditValues {
  return {
    items: itemsFromDetail(record.checklist),
    perfConcerns: record.perfConcerns ?? "",
    supervisorNotes: record.supervisorNotes ?? "",
    removedAttachmentIds: [],
    files: [],
    existingCount: record.attachments.length,
  };
}

/**
 * The edit page (BR-CCH-004 / BR-SIG-002: while Pending): ticks and their "Others" text, the two rich fields,
 * attachments to remove (soft delete on the server) and new PDFs. Employee, department and coaching date never
 * change. A 409 (signed or changed meanwhile) or a 404 shows the server's message and reloads the log; a 400 lands
 * on its field, except a removed attachment that is no longer on the log, which toasts and reloads the log.
 */
export function useCoachingEditForm(record: CoachingDetailDto) {
  const navigate = useNavigate();
  const update = coachingQueries.useUpdate();
  const invalidate = useInvalidateCoaching();
  const values = useMemo(() => valuesFrom(record), [record]);
  const form = useForm<CoachingEditValues>({
    resolver: yupResolver(coachingEditSchema),
    values,
    mode: "onSubmit",
  });
  const removed = useWatch({ control: form.control, name: "removedAttachmentIds" });

  /** Marks a saved attachment for removal, or keeps it again. The 5-file cap is re-checked at once. */
  function toggleRemoved(attachmentId: number) {
    const next = removed.includes(attachmentId) ? removed.filter((id) => id !== attachmentId) : [...removed, attachmentId];
    form.setValue("removedAttachmentIds", next, { shouldDirty: true });
    void form.trigger("files");
  }

  const save = form.handleSubmit(async (edited) => {
    const { ticks, formIndexes } = toTicks(edited.items);
    try {
      await update.mutateAsync({
        id: record.id,
        payload: {
          ticks,
          perfConcerns: edited.perfConcerns,
          supervisorNotes: edited.supervisorNotes,
          removedAttachmentIds: edited.removedAttachmentIds,
          files: edited.files,
        },
      });
      toast.success("Coaching log updated successfully.");
      void navigate(coachingPath(record.id));
    } catch (error) {
      // The message ("... Reload the page.") is toasted; the log reloads, so the saved list shows what is live now.
      if (isStaleRemoval(error)) void invalidate();
      const fields = [...FIELDS, ...checklistFieldNames(edited.items)];
      if (applyServerErrors(form, fields, remapTickErrors(error, formIndexes))) return;
      toast.error(apiErrorMessage(error, "Failed to update the coaching log. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
    }
  });

  // The shared sections are written against the fields both forms carry.
  const content = form as unknown as UseFormReturn<CoachingContentValues>;

  return { form, content, removed, toggleRemoved, save, isSaving: update.isPending };
}

export type CoachingEdit = ReturnType<typeof useCoachingEditForm>;
