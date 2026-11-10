import { Controller, useFormContext } from "react-hook-form";
import { Checkbox } from "@shared/components/ui/checkbox";
import { Label } from "@shared/components/ui/label";

interface CheckboxFieldProps {
  name: string;
  label: string;
  /** Optional hint rendered under the label, e.g. what turning the flag off does. */
  description?: string;
  disabled?: boolean;
}

/**
 * The boolean counterpart to the other fields. Radix's Checkbox is a controlled
 * primitive rather than a native input, so this goes through `Controller` like
 * `SelectField` does — `register` alone would never receive its changes.
 *
 * Two details worth keeping:
 *
 * - **`indeterminate` never reaches form state.** Radix types `onCheckedChange` as
 *   `boolean | "indeterminate"`. Nothing here sets a mixed state today, but coercing
 *   with `=== true` means a schema's `yup.boolean()` cannot be handed the string if
 *   one is ever introduced upstream.
 * - **The value is coerced on the way in, too.** A nullable boolean in the schema
 *   (`isParent`, `isSubParent`) arrives as `null`, which Radix would treat as
 *   uncontrolled and warn about; `?? false` keeps the input controlled for its
 *   whole life.
 */
export function CheckboxField({ name, label, description, disabled = false }: CheckboxFieldProps) {
  const { control, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Controller
        control={control}
        name={name}
        render={({ field }) => (
          <div className="flex items-center gap-2">
            <Checkbox
              id={name}
              checked={field.value ?? false}
              disabled={disabled}
              onBlur={field.onBlur}
              onCheckedChange={(checked) => field.onChange(checked === true)}
            />
            <Label htmlFor={name}>{label}</Label>
          </div>
        )}
      />
      {description ? <p className="text-sm text-muted-foreground">{description}</p> : null}
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
