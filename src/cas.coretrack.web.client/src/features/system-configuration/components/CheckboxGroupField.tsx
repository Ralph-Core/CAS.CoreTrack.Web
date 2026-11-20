import { Controller, useFormContext } from "react-hook-form";
import { Checkbox } from "@shared/components/ui/checkbox";
import { Label } from "@shared/components/ui/label";

interface Option {
  value: number;
  label: string;
}

interface Props {
  name: string;
  label: string;
  options: Option[];
}

/** Multi-select as a checkbox list; the form value is the array of selected ids. */
export function CheckboxGroupField({ name, label, options }: Props) {
  const { control, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <fieldset className="space-y-1.5">
      <legend className="text-sm font-medium">{label}</legend>
      <Controller
        control={control}
        name={name}
        render={({ field }) => {
          const selected: number[] = field.value ?? [];
          return (
            <div className="max-h-40 space-y-2 overflow-y-auto rounded-md border p-3">
              {options.length === 0 ? (
                <p className="text-sm text-muted-foreground">No access types available.</p>
              ) : null}
              {options.map((option) => {
                const id = `${name}-${option.value}`;
                return (
                  <div key={option.value} className="flex items-center gap-2">
                    <Checkbox
                      id={id}
                      checked={selected.includes(option.value)}
                      onCheckedChange={(checked) =>
                        field.onChange(
                          checked === true
                            ? [...selected, option.value]
                            : selected.filter((value) => value !== option.value),
                        )
                      }
                    />
                    <Label htmlFor={id}>{option.label}</Label>
                  </div>
                );
              })}
            </div>
          );
        }}
      />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </fieldset>
  );
}
