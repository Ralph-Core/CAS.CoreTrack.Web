import { useId } from "react";
import { useWatch, type UseFormReturn } from "react-hook-form";
import { Label } from "@shared/components/ui/label";
import { Textarea } from "@shared/components/ui/textarea";
import { CheckTileGroup } from "@shared/coretrack/components/CheckTileGroup";
import { groupChecklist, type ChecklistGroup } from "@features/coaching/lib/checklist";
import { othersLabel } from "@features/coaching/lib/coachingRules";
import type { CoachingContentValues } from "@features/coaching/schema";

interface ChecklistFieldsProps {
  form: UseFormReturn<CoachingContentValues>;
  disabled?: boolean;
}

/**
 * The four checklists as tile groups (BR-CCH-001), each in its category and item order. Ticking an "Others"
 * item reveals its required text (BR-CCH-002). A tick recorded on a log whose item has since been retired stays
 * shown and ticked, marked "No longer offered" (BR-CCH-005); it can be unticked but not added to a new log.
 */
export function ChecklistFields({ form, disabled = false }: ChecklistFieldsProps) {
  const items = useWatch({ control: form.control, name: "items" });
  const groups = groupChecklist(items);

  function setTicks(group: ChecklistGroup, next: readonly string[]) {
    const { isSubmitted } = form.formState;
    for (const { item, index } of group.entries) {
      const ticked = next.includes(String(item.itemId));
      if (ticked === item.ticked) continue;
      form.setValue(`items.${index}.ticked`, ticked, { shouldDirty: true });
      form.clearErrors(`items.${index}.ticked`); // a server "no longer available" message goes with the change
      if (isSubmitted) void form.trigger(`items.${index}.specifics`);
    }
  }

  return (
    <div className="grid min-w-0 gap-6 xl:grid-cols-2">
      {groups.map((group) => (
        <CheckTileGroup
          key={group.categoryId}
          label={group.name}
          columns={1}
          disabled={disabled}
          options={group.entries.map(({ item }) => ({
            value: String(item.itemId),
            label: item.name,
            description: item.retired ? "No longer offered" : undefined,
          }))}
          value={group.entries.filter(({ item }) => item.ticked).map(({ item }) => String(item.itemId))}
          onChange={(next) => setTicks(group, next)}
          error={group.entries.map(({ index }) => form.formState.errors.items?.[index]?.ticked?.message).find(Boolean)}
        >
          {group.entries
            .filter(({ item }) => item.ticked && item.requiresExplanation)
            .map(({ index }) => (
              <OthersText key={index} form={form} index={index} label={othersLabel(group.code)} disabled={disabled} />
            ))}
        </CheckTileGroup>
      ))}
    </div>
  );
}

/** The "Others" explanation under its tile (old form: "Specify General Coaching" / "Please specify:"). */
function OthersText({
  form, index, label, disabled,
}: { form: UseFormReturn<CoachingContentValues>; index: number; label: string; disabled: boolean }) {
  const id = useId();
  const error = form.formState.errors.items?.[index]?.specifics?.message;
  return (
    <div className="space-y-1.5 pt-1">
      <Label htmlFor={id}>{label}<span aria-hidden className="text-destructive">*</span></Label>
      <Textarea
        id={id} rows={2} placeholder="Enter details..." aria-required disabled={disabled}
        aria-invalid={error ? true : undefined} aria-describedby={error ? `${id}-error` : undefined}
        {...form.register(`items.${index}.specifics`)}
      />
      {error ? <p id={`${id}-error`} role="alert" className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
