import { useId } from "react";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";
import { cn } from "@shared/lib/cn";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import {
  PERIOD_PRESET_LABELS, PERIOD_PRESETS, matchPreset, presetRange, type DateRange, type PeriodPreset,
} from "@shared/coretrack/lib/period";

export interface PeriodPickerProps {
  /** Group label, e.g. "Evaluation Period". */
  label: string;
  /** Inclusive `YYYY-MM-DD` range, or null when nothing is chosen. */
  value: DateRange | null;
  onChange: (next: DateRange) => void;
  /** Which shortcuts to offer, in order. Default: This month, Last month, Last 3 months. */
  presets?: readonly PeriodPreset[];
  /** Show From / To date inputs for a custom range. Default true. */
  showDates?: boolean;
  disabled?: boolean;
  /** Marks the group required: a red asterisk after the label and aria-required on the dates. */
  required?: boolean;
  /** Inline error, e.g. from yup or applyServerErrors. */
  error?: string;
  /** The instant presets are computed from (Manila calendar). Default: now. */
  now?: Date;
  className?: string;
}

/**
 * Period shortcuts as outlined pills, the one matching the current range highlighted,
 * plus optional From / To dates. Presets use Manila dates whatever the browser's zone.
 */
export function PeriodPicker({
  label, value, onChange, presets = PERIOD_PRESETS, showDates = true, disabled = false, required = false, error, now,
  className,
}: PeriodPickerProps) {
  const id = useId();
  const current = matchPreset(value, now);
  const errorId = `${id}-error`;

  return (
    <fieldset
      className={cn("min-w-0 space-y-2", className)}
      disabled={disabled}
      aria-describedby={error ? errorId : undefined}
    >
      <legend className="text-sm font-medium">
        {label}
        {required ? <span aria-hidden className="text-destructive">*</span> : null}
      </legend>
      <div role="group" aria-label={`${label} shortcuts`} className="flex flex-wrap gap-2">
        {presets.map((preset) => (
          <button
            key={preset}
            type="button"
            aria-pressed={current === preset}
            data-selected={current === preset || undefined}
            onClick={() => onChange(presetRange(preset, now))}
            className={cn(PILL_CLASS, SELECTED_CLASS)}
          >
            {PERIOD_PRESET_LABELS[preset]}
          </button>
        ))}
      </div>
      {showDates ? (
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1.5">
            <Label htmlFor={`${id}-start`}>From</Label>
            <Input
              id={`${id}-start`}
              type="date"
              value={value?.start ?? ""}
              max={value?.end || undefined}
              aria-required={required || undefined}
              aria-invalid={error ? true : undefined}
              onChange={(e) => onChange({ start: e.target.value, end: value?.end ?? "" })}
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor={`${id}-end`}>To</Label>
            <Input
              id={`${id}-end`}
              type="date"
              value={value?.end ?? ""}
              min={value?.start || undefined}
              aria-required={required || undefined}
              aria-invalid={error ? true : undefined}
              onChange={(e) => onChange({ start: value?.start ?? "", end: e.target.value })}
            />
          </div>
        </div>
      ) : null}
      {error ? <p id={errorId} className="text-sm text-destructive">{error}</p> : null}
    </fieldset>
  );
}
