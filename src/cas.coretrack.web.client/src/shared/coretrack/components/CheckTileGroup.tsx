import { useId, type ReactNode } from "react";
import { Checkbox } from "@shared/components/ui/checkbox";
import { cn } from "@shared/lib/cn";
import { SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { toggleSelection } from "@shared/coretrack/lib/selection";

export interface CheckTileOption {
  value: string;
  label: string;
  description?: string;
  disabled?: boolean;
}

export interface CheckTileGroupProps {
  /** Group label (the fieldset legend), e.g. "Follow Through". */
  label: string;
  description?: ReactNode;
  options: readonly CheckTileOption[];
  /** Selected values; returned in the options' order. */
  value: readonly string[];
  onChange: (next: string[]) => void;
  /** Read-only record (locked or view-only): shows the choices, no changes. */
  readOnly?: boolean;
  disabled?: boolean;
  /** Inline error, e.g. from yup or applyServerErrors. */
  error?: string;
  /** Tiles per row from `sm` up. Default 2. */
  columns?: 1 | 2 | 3;
  /** Content after the tiles, e.g. the conditional "Others" field. */
  children?: ReactNode;
}

const COLUMN_CLASSES: Record<NonNullable<CheckTileGroupProps["columns"]>, string> = {
  1: "",
  2: "sm:grid-cols-2",
  3: "sm:grid-cols-2 lg:grid-cols-3",
};

/**
 * Checklist as tiles: each option is a whole clickable tile with a checkbox. Tab moves
 * between tiles, Space toggles. Selected tiles use the pill selection style.
 */
export function CheckTileGroup({
  label, description, options, value, onChange, readOnly = false, disabled = false, error,
  columns = 2, children,
}: CheckTileGroupProps) {
  const baseId = useId();
  const errorId = `${baseId}-error`;
  const descriptionId = `${baseId}-description`;
  const order = options.map((option) => option.value);
  const locked = readOnly || disabled;

  return (
    <fieldset
      className="min-w-0 space-y-2"
      aria-describedby={[description ? descriptionId : "", error ? errorId : ""].join(" ").trim() || undefined}
      aria-invalid={error ? true : undefined}
    >
      <legend className="text-sm font-medium">{label}</legend>
      {description ? <div id={descriptionId} className="text-sm text-muted-foreground">{description}</div> : null}
      <div className={cn("grid gap-2", COLUMN_CLASSES[columns])}>
        {options.map((option, index) => {
          const id = `${baseId}-${index}`;
          const checked = value.includes(option.value);
          const optionDisabled = locked || option.disabled;
          return (
            <label
              key={option.value}
              htmlFor={id}
              data-selected={checked || undefined}
              className={cn(
                "flex items-start gap-3 rounded-lg border border-border bg-background px-3 py-2.5 text-sm transition-colors has-focus-visible:ring-3 has-focus-visible:ring-ring/50",
                optionDisabled ? "cursor-default" : "cursor-pointer hover:bg-muted",
                disabled || option.disabled ? "opacity-60" : "",
                SELECTED_CLASS,
              )}
            >
              <Checkbox
                id={id}
                checked={checked}
                disabled={optionDisabled}
                aria-readonly={readOnly || undefined}
                onCheckedChange={(next) => onChange(toggleSelection(order, value, option.value, next === true))}
                className="mt-0.5 disabled:cursor-default disabled:opacity-100"
              />
              <span className="min-w-0 space-y-0.5">
                <span className="block leading-snug">{option.label}</span>
                {option.description ? (
                  <span className="block text-xs font-normal text-muted-foreground">{option.description}</span>
                ) : null}
              </span>
            </label>
          );
        })}
      </div>
      {children}
      {error ? <p id={errorId} className="text-sm text-destructive">{error}</p> : null}
    </fieldset>
  );
}
