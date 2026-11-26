import { Controller, type Control, type FieldValues, type Path } from "react-hook-form";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { COACHING_RICH_FEATURES, COACHING_RICH_LIMITS, type CoachingRichField } from "@features/coaching/lib/richFields";

interface RichFieldsProps<TValues extends FieldValues> {
  control: Control<TValues>;
  /** `CONCERN_FIELDS` or `ACKNOWLEDGE_FIELDS`; each name is a string field of the form. */
  fields: readonly CoachingRichField[];
  /** The edit form: a saved value Quill rewrites on load must not mark the form changed. */
  ignoreLoadChanges?: boolean;
  disabled?: boolean;
}

/**
 * Coaching's required rich-text editors (ruling R6, BR-CCH-004): tables and images, the Scorecard Supervisor
 * Comments limits; the server sanitises and checks them again.
 */
export function RichFields<TValues extends FieldValues>({ control, fields, ignoreLoadChanges = false, disabled = false }: RichFieldsProps<TValues>) {
  return (
    <div className="min-w-0 space-y-4">
      {fields.map((spec) => (
        <Controller
          key={spec.name}
          control={control}
          name={spec.name as Path<TValues>}
          render={({ field, fieldState }) => (
            <RichTextField
              label={spec.label} required placeholder={spec.placeholder} minHeight="9rem"
              value={(field.value as string | undefined) ?? ""} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref}
              error={fieldState.error?.message} readOnly={disabled}
              features={COACHING_RICH_FEATURES} limits={COACHING_RICH_LIMITS} imageMessages={spec.images}
              ignoreLoadChanges={ignoreLoadChanges}
            />
          )}
        />
      ))}
    </div>
  );
}
