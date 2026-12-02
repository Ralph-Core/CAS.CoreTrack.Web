import { useId, type ReactNode } from "react";
import { Controller, type Control } from "react-hook-form";
import { Label } from "@shared/components/ui/label";
import { Textarea } from "@shared/components/ui/textarea";
import { CheckTileGroup } from "@shared/coretrack/components/CheckTileGroup";
import type { TickOption } from "@features/violationReports/lib/cascade";
import type { OvrContentValues } from "@features/violationReports/schema";

interface TickStepProps {
  label: string;
  description?: ReactNode;
  options: readonly TickOption[];
  ticked: readonly number[];
  onChange: (ids: number[]) => void;
  error?: string;
  disabled?: boolean;
  /** The "Please specify:" fields of this step's ticked options. */
  children?: ReactNode;
}

/**
 * One cascade step as a tile group (every step is multi-select, BR-OVR-001). A tick kept on the report but no longer
 * offered stays shown and ticked, marked "No longer offered" (ruling R14).
 */
export function TickStep({ label, description, options, ticked, onChange, error, disabled = false, children }: TickStepProps) {
  return (
    <CheckTileGroup
      label={label}
      description={description}
      columns={2}
      disabled={disabled}
      options={options.map((o) => ({ value: String(o.id), label: o.name, description: o.retired ? "No longer offered" : undefined }))}
      value={ticked.map(String)}
      onChange={(next) => onChange(next.map(Number))}
      error={error}
    >
      {children}
    </CheckTileGroup>
  );
}

type SpecificsName = `violations.${number}.specifics` | `offenseItems.${number}.specifics`;

/** BR-OVR-002: the "Please specify:" text under a ticked "Others" row (required, plain text). */
export function SpecificsField({
  control, name, label, maxLength, disabled,
}: { control: Control<OvrContentValues>; name: SpecificsName; label: string; maxLength: number; disabled?: boolean }) {
  const id = useId();
  return (
    <Controller
      control={control}
      name={name}
      render={({ field, fieldState }) => (
        <div className="space-y-1.5 pt-1">
          <Label htmlFor={id}>
            Please specify ({label}):<span aria-hidden className="text-destructive">*</span>
          </Label>
          <Textarea
            id={id} rows={2} placeholder="Enter details..." aria-required disabled={disabled} maxLength={maxLength}
            aria-invalid={fieldState.error ? true : undefined} aria-describedby={fieldState.error ? `${id}-error` : undefined}
            value={field.value} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref}
          />
          {fieldState.error ? <p id={`${id}-error`} role="alert" className="text-sm text-destructive">{fieldState.error.message}</p> : null}
        </div>
      )}
    />
  );
}
