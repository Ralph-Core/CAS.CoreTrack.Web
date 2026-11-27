import { useId } from "react";
import type { UseFormRegisterReturn } from "react-hook-form";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";

interface DateFieldProps {
  label: string;
  registration: UseFormRegisterReturn;
  required?: boolean;
  error?: string;
  disabled?: boolean;
}

/** A labelled native date input (`yyyy-MM-dd`) with its inline error, as Scorecard's Evaluation Date. */
export function DateField({ label, registration, required = false, error, disabled = false }: DateFieldProps) {
  const id = useId();
  return (
    <div className="min-w-0 space-y-1.5">
      <Label htmlFor={id}>
        {label}
        {required ? <span aria-hidden className="text-destructive">*</span> : null}
      </Label>
      <Input
        id={id} type="date" aria-required={required || undefined} disabled={disabled}
        aria-invalid={error ? true : undefined} aria-describedby={error ? `${id}-error` : undefined}
        {...registration}
      />
      {error ? <p id={`${id}-error`} role="alert" className="text-sm text-destructive">{error}</p> : null}
    </div>
  );
}
