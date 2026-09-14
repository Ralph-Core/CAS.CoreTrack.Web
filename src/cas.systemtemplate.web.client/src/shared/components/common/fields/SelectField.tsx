import { Controller, useFormContext } from "react-hook-form";
import { Label } from "@shared/components/ui/label";
import {
  Select, SelectContent, SelectItem, SelectTrigger, SelectValue,
} from "@shared/components/ui/select";

export interface SelectOption {
  value: number | string;
  label: string;
}

interface SelectFieldProps {
  name: string;
  label: string;
  options: SelectOption[];
  placeholder?: string;
  /** Radix Select works in strings; set this when the form value is numeric. */
  numeric?: boolean;
  /** Shows the current selection but blocks changes, keeping the value in form state. */
  disabled?: boolean;
}

export function SelectField({
  name, label, options, placeholder = "Select…", numeric = false, disabled = false,
}: SelectFieldProps) {
  const { control, formState } = useFormContext();
  const error = formState.errors[name]?.message as string | undefined;

  return (
    <div className="space-y-1.5">
      <Label htmlFor={name}>{label}</Label>
      <Controller
        control={control}
        name={name}
        render={({ field }) => (
          <Select
            value={field.value === undefined || field.value === null ? "" : String(field.value)}
            disabled={disabled}
            onValueChange={(value) => field.onChange(numeric ? Number(value) : value)}
          >
            <SelectTrigger id={name}>
              <SelectValue placeholder={placeholder} />
            </SelectTrigger>
            <SelectContent>
              {options.map((option) => (
                <SelectItem key={option.value} value={String(option.value)}>
                  {option.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        )}
      />
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
